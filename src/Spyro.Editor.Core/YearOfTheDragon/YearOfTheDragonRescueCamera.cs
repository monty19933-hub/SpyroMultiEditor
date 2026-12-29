using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Runs the rescue shot from the level's per-frame hook, including frames where the statue stops updating.</summary>
internal static class YearOfTheDragonRescueCamera
{
    private const uint Magic = 0x4D414352; // RCAM
    private const uint DepartureMagic = 0x44584652; // RFXD
    private const uint CounterMagic = 0x52544352; // RCTR
    private const uint SceneMagic = 0x324D4352; // RCM2
    private const uint CompactMagic = 0x504D4352; // RCMP
    private const uint LegacySpeechMagic = 0x48435053; // SPCH
    private const uint SpeechMagic = 0x32435053; // SPC2
    private const uint SpeechHudMagic = 0x33435053; // SPC3
    private const uint SpeechShotsMagic = 0x34435053; // SPC4
    private const uint SpeechShotsHudMagic = 0x35435053; // SPC5
    private const uint SpeechActorMagic = 0x36435053; // SPC6
    private const uint SpeechActorHudMagic = 0x37435053; // SPC7
    private const int LegacyCompactCameraBytes = 1288;
    private const int SceneRecordBytes = 12;
    private const int SceneTail = DragonRescueCaption.StorageBytes + SceneRecordBytes;
    internal const uint FixedFlag = 0x8006E21D, FixedPose = 0x8006E2C0;
    internal const uint ContactCooldown = 0x8007068C, SoundChannels = 0x8006FDC4;
    internal const uint SparxMoby = 0x8006C73C;
    internal const uint Angle = 0x8004E8A4, HorizontalLength = 0x8004EE0C;
    internal const int Sector = YearOfTheDragonObjectiveCode.Sector, CaptionBytes = 2 * Sector, VoicedBytes = 3 * Sector;
    private const int LegacyDepartureBytes = 3 * Sector;
    private const int FrameHook = YearOfTheDragonFlyIn.FrameHookOffset;
    private const uint LastCheckedAddress = 0x8007B874, ActiveActors = 0x8006E868;
    private static readonly FixedDragonRescueCamera.Host CameraHost = new(YearOfTheDragonFlyIn.Camera, FixedFlag, FixedPose,
        YearOfTheDragonFlyIn.Spyro, Angle, HorizontalLength, SubmitOnStart: true, Ray: 0x8001837C,
        RayHit: 0x800719E0, ContactCooldown: ContactCooldown, ModelTable: YearOfTheDragonObjectiveCode.ModelTable, SineTable: 0x80065978,
        SparxMoby: SparxMoby, SpeechMode: 0x8006E594, PendingSpeech: 0x8006E5D4, Facing: SceneFacing.YearOfTheDragon,
        FacingTurnsDragon: true);
    private static readonly int BareCameraBytes = Program(0x80100000, 0x80101000).Words.Length * 4;
    private static readonly DragonRescueDeparture.Host DepartureHost =
        new(YearOfTheDragonObjectiveCode.ParticleHook, 0x8006C8A0, SineTable: 0x80065978, SuppressRideFlash: true);
    private static readonly int TailBytes = DepartureTail(0x80100000, 0x80101000).Length * 4;
    private static readonly int CompactCameraBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000).Camera.Length * 4;
    private static readonly int CompactHudCameraBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000, hud: true).Camera.Length * 4;
    private static readonly int CompactShotsCameraBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000, shots: true, sparx: false).Camera.Length * 4;
    private static readonly int CompactShotsHudCameraBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000, hud: true, shots: true, sparx: false).Camera.Length * 4;
    private static readonly int CompactSparxCameraBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000, shots: true).Camera.Length * 4;
    private static readonly int CompactSparxHudCameraBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000, hud: true, shots: true).Camera.Length * 4;

    // With a compact scene, the actor code fits after the objective table in campaigns
    // that already need two sectors for the table. Neither rescue sector grows.
    internal static readonly int CompactActorBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000,
        hud: true, shots: true, actorAt: 0x80103000).Actors.Length * 4;
    internal static readonly int CompactMeshActorBytes = CompactProgram(0x80100000, 0x80101000, 0x80102000,
        hud: true, shots: true, actorAt: 0x80103000, actorBounds: [0xFF, 0xFF, 0, 0]).Actors.Length * 4 - 4;

    internal enum Scene { Pickup, Camera, Named, CompactSpeech, CompactShots, Speech }

    internal static Scene BestScene(byte[] overlay, int room, bool hasCaption, bool hasDialogue)
    {
        if (hasDialogue)
        {
            if (hasCaption && room >= VoicedBytes) return Scene.Speech;
            if (room >= CompactStorageBytes(overlay, shots: true)) return Scene.CompactShots;
            if (room >= CompactStorageBytes(overlay)) return Scene.CompactSpeech;
        }
        if (hasCaption && room >= CaptionBytes) return Scene.Named;
        return room >= BareStorageBytes(overlay) ? Scene.Camera : Scene.Pickup;
    }

    internal static int BareStorageBytes(byte[] overlay) => CanPlaceCameraTail(overlay) ? 0 : Sector;
    private static int CompactBytes(bool hud, bool shots) => (hud, shots) switch
    {
        (true, true) => CompactShotsHudCameraBytes,
        (true, false) => CompactHudCameraBytes,
        (false, true) => CompactShotsCameraBytes,
        _ => CompactCameraBytes,
    };

    internal static int CompactStorageBytes(byte[] overlay, bool hud = false, bool shots = false) =>
        (CanPlaceCompactTail(overlay, CompactBytes(hud, shots)) ? 1 + (shots ? 1 : 0) : 2 + (shots ? 1 : 0)) * Sector;

    internal static (byte[] Overlay, uint Start, uint PutAway, uint[] Actors, uint CrystalOpening) AddToOverlay(byte[] overlay, string? caption = null,
        bool voiced = false, bool departureEffects = false, byte[]? counterArt = null, byte? localDeparture = null,
        bool compactVoice = false, bool compactHud = false, bool compactShots = false, bool actorSight = false,
        int compactActorOffset = 0, ReadOnlySpan<byte> actorBounds = default, Action<int, int>? spare = null)
    {
        if (compactVoice) return AddCompact(overlay, localDeparture, compactHud, compactShots, compactActorOffset, actorBounds, spare);
        departureEffects &= voiced;
        actorSight &= voiced;
        if (!voiced || caption == null || counterArt is not null && !DragonRescueCounter.ValidArt(counterArt))
            counterArt = null;
        int tail = departureEffects && CanPlaceDepartureTail(overlay) ? DepartureTailAt(overlay) : -1;
        bool extraSector = departureEffects && tail < 0;
        // A spoken scene keeps its three sectors: when even its smallest form cannot carry the departure's sparkles there
        // too (a level with no room for them in its own padding), it leaves them out rather than stopping Create BIN.
        if (extraSector && voiced && caption != null && counterArt == null && !actorSight
            && Assemble(0x80100000, 0x80100000, caption, true, true, 0, null, 0, localDeparture, false, sparx: false).Words.Length * 4
                + SceneTail > VoicedBytes)
            extraSector = false;
        bool usesPadding = caption == null && !voiced && CanPlaceCameraTail(overlay);
        int start = usesPadding ? UncheckedTailAt(overlay, BareCameraBytes) : overlay.Length;
        uint at = YearOfTheDragonObjectiveCode.OverlayBase + (uint)start;
        uint frame = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(FrameHook));
        uint tailAddress = tail >= 0 ? YearOfTheDragonObjectiveCode.OverlayBase + (uint)tail : 0;
        int reserve = usesPadding ? 0 : counterArt != null || actorSight
            ? VoicedStorage(extraSector, counterArt, caption, localDeparture, actorSight)
            : StorageBytes(voiced, caption != null);
        uint count = counterArt == null ? 0 : YearOfTheDragonObjectiveCode.CountAddress(at + (uint)reserve);
        var (words, labels) = Program(at, frame, caption, voiced, extraSector, tailAddress == 0 ? 0 : tailAddress + 4,
            counterArt, count, localDeparture, actorSight);
        if ((counterArt != null || actorSight) && words.Length * 4 + SceneTail > reserve)
            throw new InvalidOperationException("The dragon rescue exceeds its reserved code and data.");
        if (usesPadding) spare?.Invoke(start + words.Length * 4, PaddingEnd(start));
        else
        {
            spare?.Invoke(start + words.Length * 4, start + reserve - SceneTail);
            SparePadding(overlay, departureEffects && tail >= 0 ? TailBytes : 0, spare);
        }
        byte[] result = new byte[overlay.Length + reserve];
        overlay.CopyTo(result, 0);
        if (tail >= 0)
        {
            uint[] effects = DepartureTail(tailAddress, labels["RescueVoiceData"]);
            for (int i = 0; i < effects.Length; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(tail + 4 * i), effects[i]);
        }
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(start + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(FrameHook), labels["RescueFrame"]);
        if (caption != null)
            Encoding.ASCII.GetBytes(caption).CopyTo(result, result.Length - DragonRescueCaption.StorageBytes);
        if (voiced)
        {
            var metadata = result.AsSpan(result.Length - SceneTail);
            BinaryPrimitives.WriteUInt32LittleEndian(metadata, counterArt == null ? SceneMagic : CounterMagic);
            if (counterArt != null)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(metadata[4..], labels["RescueCounterArt"] - at);
                BinaryPrimitives.WriteUInt16LittleEndian(metadata[8..], (ushort)counterArt.Length);
            }
            metadata[10] = extraSector ? (byte)1 : (byte)0;
            metadata[11] = actorSight ? (byte)1 : (byte)0;
        }
        return (result, labels[caption == null ? "RescueCameraStart" : "RescueSceneStart"],
            voiced ? labels["RescueVoicePutAway"] : 0, [],
            voiced && caption != null ? labels["RescueCameraStart"] : 0);
    }

    private static (byte[] Overlay, uint Start, uint PutAway, uint[] Actors, uint CrystalOpening) AddCompact(byte[] overlay, byte? localDeparture,
        bool hud, bool shots, int actorOffset, ReadOnlySpan<byte> actorBounds, Action<int, int>? spare)
    {
        int cameraBytes = CompactBytes(hud, shots);
        bool usesPadding = CanPlaceCompactTail(overlay, cameraBytes);
        int start = usesPadding ? UncheckedTailAt(overlay, cameraBytes) : overlay.Length;
        int shotCode = overlay.Length + (usesPadding ? 0 : Sector);
        int speech = shotCode + (shots ? Sector : 0);
        const uint address = YearOfTheDragonObjectiveCode.OverlayBase;
        uint frame = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(FrameHook));
        uint actorAt = actorOffset == 0 ? 0 : address + (uint)(speech + Sector + actorOffset);
        // Use the follower mask within the scene's existing footprint, including when a full camera sector fits.
        bool sparx = !usesPadding || CanPlaceCompactTail(overlay, hud ? CompactSparxHudCameraBytes : CompactSparxCameraBytes);
        var program = CompactProgram(address + (uint)start, address + (uint)speech, frame, localDeparture, hud, shots, actorAt,
            actorBounds, sparx);
        spare?.Invoke(start + 4 * program.Camera.Length, usesPadding ? PaddingEnd(start) : start + Sector);
        if (!usesPadding) SparePadding(overlay, 0, spare);
        byte[] result = new byte[speech + Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < program.Camera.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(start + 4 * i), program.Camera[i]);
        for (int i = 0; i < program.Shots.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(shotCode + 4 * i), program.Shots[i]);
        for (int i = 0; i < program.Speech.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(speech + 4 * i), program.Speech[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(FrameHook), program.Labels["RescueFrame"]);
        return (result, program.Labels["RescueSceneStart"], program.Labels["RescueVoicePutAway"], program.Actors,
            shots ? program.Labels["RescueCameraStart"] : 0);
    }

    private static int PaddingEnd(int at) => (at + Sector - 1) & ~(Sector - 1);

    /// <summary>What a level's own last sector has left after its code and <paramref name="used"/> bytes of the scene's.</summary>
    private static void SparePadding(byte[] overlay, int used, Action<int, int>? spare)
    {
        int at = UncheckedTailAt(overlay, 4);
        if (at >= 0) spare?.Invoke(at + used, PaddingEnd(at));
    }

    private static int CameraAt(byte[] overlay, int objectives)
    {
        if (objectives < 2 * Sector || objectives > overlay.Length) return -1;
        uint frame = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(FrameHook));
        uint start = unchecked(frame - YearOfTheDragonObjectiveCode.OverlayBase - 8);
        if (start < Sector || start > (uint)(objectives - 8)) return -1;
        uint tag = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)start));
        if (tag == CompactMagic)
        {
            int cameraBytes = ReadCompactCameraBytes(overlay, objectives);
            if (cameraBytes == 0) return -1;
            int tail = CompactTailBytes(overlay, objectives);
            if (start % Sector == 0) return start == objectives - tail - Sector ? (int)start : -1;
            return (int)start == UncheckedTailAt(overlay, cameraBytes) && start + cameraBytes <= objectives - tail
                ? (int)start : -1;
        }
        if (tag != Magic) return -1;
        if (start % Sector == 0) return start <= objectives - Sector ? (int)start : -1;
        return (int)start == UncheckedTailAt(overlay, BareCameraBytes) && start + BareCameraBytes <= objectives ? (int)start : -1;
    }

    private static int ReadCompactCameraBytes(byte[] overlay, int objectives)
    {
        var speech = overlay.AsSpan(objectives - Sector, Sector);
        uint tag = BinaryPrimitives.ReadUInt32LittleEndian(speech);
        if (tag == LegacySpeechMagic) return LegacyCompactCameraBytes;
        if (tag is not (SpeechMagic or SpeechHudMagic or SpeechShotsMagic or SpeechShotsHudMagic or SpeechActorMagic or SpeechActorHudMagic)) return 0;
        uint bytes = BinaryPrimitives.ReadUInt32LittleEndian(speech[4..]);
        return bytes is >= 16 and <= Sector && bytes % 4 == 0 ? (int)bytes : 0;
    }

    internal static bool Precedes(byte[] overlay, int objectives) => CameraAt(overlay, objectives) >= 0;
    internal static bool CompactVoice(byte[] overlay, int objectives) =>
        CameraAt(overlay, objectives) is var start && start >= 0 && IsCompact(overlay, start);

    internal static bool CompactHud(byte[] overlay, int objectives) => CompactVoice(overlay, objectives)
        && CompactSpeechTag(overlay, objectives) is SpeechHudMagic or SpeechShotsHudMagic or SpeechActorHudMagic;

    internal static bool CompactShots(byte[] overlay, int objectives) => CompactVoice(overlay, objectives)
        && CompactTailBytes(overlay, objectives) == 2 * Sector;

    private static uint CompactSpeechTag(byte[] overlay, int objectives) =>
        BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(objectives - Sector));

    private static int CompactTailBytes(byte[] overlay, int objectives) =>
        CompactSpeechTag(overlay, objectives) is SpeechShotsMagic or SpeechShotsHudMagic or SpeechActorMagic or SpeechActorHudMagic
            ? 2 * Sector : Sector;

    internal static bool Voiced(byte[] overlay, int objectives) =>
        CameraAt(overlay, objectives) is var start && start >= 0 &&
        (IsCompact(overlay, start) || start % Sector == 0 && DragonRescueDialogue.HasVoice(overlay.AsSpan(start, objectives - start)));

    internal static bool DepartureEffects(byte[] overlay, int objectives)
    {
        int start = CameraAt(overlay, objectives);
        if (start < 0) return false;
        if (IsCompact(overlay, start)) return true;
        if (start % Sector != 0) return false;
        if (CarriesDepartureTail(overlay)) return true;
        var metadata = overlay.AsSpan(objectives - SceneTail, SceneRecordBytes);
        uint tag = BinaryPrimitives.ReadUInt32LittleEndian(metadata);
        return tag is SceneMagic or CounterMagic ? metadata[10] == 1 : objectives - start == LegacyDepartureBytes;
    }

    internal static int StorageBytes(bool voiced, bool hasCaption) => voiced ? VoicedBytes : hasCaption ? CaptionBytes : Sector;

    internal static int VoicedStorage(bool extraDepartureSector, byte[]? art, string? caption, byte? localDeparture = null,
        bool actorSight = false)
    {
        var (words, _) = Program(0x80100000, 0x80100000, caption, voiced: true,
            departureEffects: extraDepartureSector, departureEntry: extraDepartureSector ? 0u : 0x80100000,
            counterArt: art, count: 0x80100000, localDeparture: localDeparture, actorSight: actorSight);
        return Math.Max(VoicedBytes, (words.Length * 4 + SceneTail + Sector - 1) / Sector * Sector);
    }

    internal static bool HasActorSight(byte[] overlay, int objectives)
    {
        int start = CameraAt(overlay, objectives);
        if (start < 0) return false;
        if (IsCompact(overlay, start))
            return CompactSpeechTag(overlay, objectives) is SpeechActorMagic or SpeechActorHudMagic;
        if (objectives - start < SceneTail) return false;
        var metadata = overlay.AsSpan(objectives - SceneTail, SceneRecordBytes);
        uint tag = BinaryPrimitives.ReadUInt32LittleEndian(metadata);
        return (tag is SceneMagic or CounterMagic) && metadata[11] == 1;
    }

    internal static byte[]? ReadCounter(byte[] overlay, int objectives)
    {
        int start = CameraAt(overlay, objectives);
        if (start < 0 || start % Sector != 0 || IsCompact(overlay, start)) return null;
        var metadata = overlay.AsSpan(objectives - SceneTail);
        if (BinaryPrimitives.ReadUInt32LittleEndian(metadata) != CounterMagic) return null;
        uint offset = BinaryPrimitives.ReadUInt32LittleEndian(metadata[4..]);
        int bytes = BinaryPrimitives.ReadUInt16LittleEndian(metadata[8..]);
        if (start + (long)offset + bytes > objectives - SceneTail) return null;
        var art = overlay.AsSpan(start + (int)offset, bytes);
        return DragonRescueCounter.ValidArt(art) ? art.ToArray() : null;
    }

    internal static bool CanPlaceCameraTail(byte[] overlay) =>
        UncheckedTailAt(overlay, BareCameraBytes) is var at && at >= 0 && overlay.AsSpan(at, BareCameraBytes).IndexOfAnyExcept((byte)0) < 0;

    private static bool CanPlaceCompactTail(byte[] overlay, int bytes) =>
        UncheckedTailAt(overlay, bytes) is var at && at >= 0 && overlay.AsSpan(at, bytes).IndexOfAnyExcept((byte)0) < 0;

    internal static bool CanPlaceDepartureTail(byte[] overlay) =>
        DepartureTailAt(overlay) is var at && at >= 0 && overlay.AsSpan(at, TailBytes).IndexOfAnyExcept((byte)0) < 0;

    private static bool CarriesDepartureTail(byte[] overlay) =>
        DepartureTailAt(overlay) is var at && at >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) == DepartureMagic;

    // The end pointer marks the bytes the original loader decodes. The rest of that sector is
    // resident, so verified zero padding can hold code without taking a new sector from the level.
    private static int DepartureTailAt(byte[] overlay) => ReleasePadding(overlay, TailBytes);

    internal static int UncheckedTailAt(byte[] overlay, int bytes)
    {
        int at = ReleasePadding(overlay, bytes);
        return at >= 0 && YearOfTheDragonObjectiveCode.OverlayBase + (uint)at > LastCheckedAddress ? at : -1;
    }

    private static int ReleasePadding(byte[] overlay, int bytes)
    {
        if (overlay.Length < Sector) return -1;
        uint end = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(4));
        if (end < YearOfTheDragonObjectiveCode.OverlayBase + Sector ||
            end > YearOfTheDragonObjectiveCode.OverlayBase + (uint)overlay.Length) return -1;
        int start = ((int)(end - YearOfTheDragonObjectiveCode.OverlayBase) + 3) & ~3;
        int sectorEnd = (start + Sector - 1) & ~(Sector - 1);
        return sectorEnd <= overlay.Length && start + bytes <= sectorEnd ? start : -1;
    }

    private static uint[] DepartureTail(uint address, uint voiceData)
    {
        var asm = new NativeCaveAssembler();
        var code = asm.Code("DepartureTail");
        var data = asm.Data("DepartureTailData");
        code.Word(DepartureMagic);
        DragonRescueDeparture.Emit(code, data, DepartureHost);
        code.Address = address;
        data.Address = address + (uint)code.Length;
        Dictionary<string, uint> labels = new() { ["RescueVoiceData"] = voiceData };
        foreach (var block in asm.Blocks)
            foreach (var (name, index) in block.Labels) labels.Add(name, block.Address + 4 * (uint)index);
        return [.. code.Encode(labels), .. data.Encode(labels)];
    }

    internal static string? ReadCaption(byte[] overlay, int objectives) =>
        CameraAt(overlay, objectives) is var start && start >= 0 && start % Sector == 0 && !IsCompact(overlay, start)
            ? DragonRescueCaption.ReadText(overlay.AsSpan(objectives - DragonRescueCaption.StorageBytes, DragonRescueCaption.StorageBytes))
            : null;

    internal static byte? ReadLocalDeparture(byte[] overlay, int objectives)
    {
        int at = CameraAt(overlay, objectives);
        if (at < 0) return null;
        if (IsCompact(overlay, at)) at = objectives - Sector;
        return at % Sector == 0 ? DragonRescueDialogue.ReadLocalDeparture(overlay.AsSpan(at, objectives - at)) : null;
    }

    private static bool IsCompact(byte[] overlay, int start) =>
        BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(start)) == CompactMagic;

    internal static byte[] Strip(byte[] overlay, int objectives, bool hasCamera)
    {
        int start = hasCamera ? CameraAt(overlay, objectives) : -1;
        if (start < 0) return overlay.AsSpan(0, objectives).ToArray();
        bool compact = IsCompact(overlay, start);
        bool usesPadding = start % Sector != 0;
        int originalLength = usesPadding ? objectives - (compact ? CompactTailBytes(overlay, objectives) : 0) : start;
        byte[] original = overlay.AsSpan(0, originalLength).ToArray();
        overlay.AsSpan(start + 4, 4).CopyTo(original.AsSpan(FrameHook));
        if (usesPadding)
            original.AsSpan(start, compact ? ReadCompactCameraBytes(overlay, objectives) : BareCameraBytes).Clear();
        else if (CarriesDepartureTail(original))
            original.AsSpan(DepartureTailAt(original), TailBytes).Clear();
        YearOfTheDragonStandOff.Clear(original);
        return original;
    }

    private static DragonRescueVoiceRuntime.Host VoiceHost(byte? localDeparture) => new(0x8004F9E4, 0x8006E594, 0x8006E5C0, 0x8006E5D4,
        YearOfTheDragonObjectiveCode.ModelTable, YearOfTheDragonObjectiveCode.Spyro, Pressed: 0x8006E61C, Angle: Angle,
        Retire: YearOfTheDragonObjectiveCode.PutAway, PlaySound: YearOfTheDragonObjectiveCode.PlaySound,
        FrameTicks: YearOfTheDragonSinkDeath.Game.Frames, LocalDeparture: localDeparture, SpatialSoundChannels: SoundChannels,
        CameraMode: YearOfTheDragonFlyIn.Camera + 0x50, PlayerMoving: YearOfTheDragonSinkDeath.Game.Moving,
        PlayerHeading: YearOfTheDragonFlyIn.SpyroYaw12, PlayerHeadingCopy: YearOfTheDragonFlyIn.SpyroYaw12b);

    internal static (uint[] Camera, uint[] Speech, IReadOnlyDictionary<string, uint> Labels, uint[] Shots, uint[] Actors) CompactProgram(
        uint cameraAt, uint speechAt, uint previousFrame, byte? localDeparture = null, bool hud = false, bool shots = false,
        uint actorAt = 0, ReadOnlySpan<byte> actorBounds = default, bool sparx = true)
    {
        var asm = new NativeCaveAssembler();
        var camera = asm.Code("RescueCompactCamera");
        (NativeCaveAssembler.Block Code, NativeCaveAssembler.Block Data)? shotStorage = shots
            ? (asm.Code("RescueCompactShots"), asm.Data("RescueCompactShotsData")) : null;
        var cameraData = shotStorage?.Data ?? asm.Data("RescueCompactCameraData");
        var actors = shots && actorAt != 0 ? asm.Code("RescueCompactActors") : null;
        var code = asm.Code("RescueCompactSpeech");
        var data = asm.Data("RescueCompactSpeechData");
        uint tag = actors != null ? (hud ? SpeechActorHudMagic : SpeechActorMagic)
            : shots ? (hud ? SpeechShotsHudMagic : SpeechShotsMagic) : (hud ? SpeechHudMagic : SpeechMagic);
        code.Word(tag).Word(0);

        // The camera can run out of the stock overlay's final sector. The disc stream and its
        // scene state live in the last appended sector immediately before the objectives table.
        camera.Word(CompactMagic).Word(previousFrame).Label("RescueFrame");
        uint count = hud ? YearOfTheDragonObjectiveCode.CountAddress(speechAt + Sector) : 0;
        EmitFrame(camera, previousFrame, "RescueSceneTick", count);
        // The spoken scene turns Spyro to the speaker when its line starts (the voice's direction).
        var host = CameraHost with
        {
            ActorList = actors == null ? 0 : ActiveActors,
            CrystalOpeningGameMode = shots ? YearOfTheDragonFlyIn.Paused : 0,
            Facing = null,
        };
        if (!sparx) host = host with { SparxMoby = 0 };
        FixedDragonRescueCamera.Emit(camera, cameraData, host, voiced: true, conversationShots: shots,
            shotStorage: shotStorage, actorStorage: actors, actorBounds: actors == null ? default : actorBounds);
        var voice = VoiceHost(localDeparture);
        // A shot block takes the pose keys out of the speech block, which leaves room for the heading code there.
        if (!shots) DragonRescueVoiceRuntime.EmitDirection(camera, voice, separate: true);
        int cameraBytes = camera.Length + (shots ? 0 : cameraData.Length);
        code.SetWord(1, (uint)cameraBytes);
        code.Label("RescueSceneStart").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        code.Jal("RescueCameraStart").Sw("a0", 20, "sp");
        code.Lw("a0", 20, "sp").Lw("ra", 16, "sp").J("RescueVoiceStart").Addiu("sp", "sp", 24);
        code.Label("RescueSceneTick").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        code.Jal("RescueVoiceTick").Sw("a0", 20, "sp");
        code.Jal("RescueDepartureDraw").Nop();
        code.Lw("a0", 20, "sp").Lw("ra", 16, "sp").J("RescueCameraTick").Addiu("sp", "sp", 24);
        // The compact camera's extra sector can also hold the longer dialogue pose table.
        DragonRescueVoiceRuntime.Emit(code, data, voice, cinematicControls: true, conversationShots: shots,
            expandedPoseData: shotStorage?.Data, separateDirection: !shots);
        DragonRescueDeparture.Emit(code, data, DepartureHost);

        camera.Address = cameraAt;
        if (shotStorage is { } view)
        {
            view.Code.Address = speechAt - Sector;
            view.Data.Address = view.Code.Address + (uint)view.Code.Length;
        }
        else cameraData.Address = cameraAt + (uint)camera.Length;
        code.Address = speechAt;
        data.Address = speechAt + (uint)code.Length;
        if (actors != null) actors.Address = actorAt;
        var labels = SceneLabels(asm);
        int speechBytes = code.Length + data.Length;
        int shotBytes = shotStorage is { } v ? v.Code.Length + v.Data.Length : 0;
        if (speechBytes > Sector || cameraBytes > Sector || shotBytes > Sector)
            throw new InvalidOperationException($"The compact rescue needs {cameraBytes:N0} camera bytes, {speechBytes:N0} speech bytes and {shotBytes:N0} shot bytes, with {Sector:N0} bytes per block.");
        uint[] cameraWords = shots ? camera.Encode(labels) : [.. camera.Encode(labels), .. cameraData.Encode(labels)];
        uint[] shotWords = shotStorage is { } shot ? [.. shot.Code.Encode(labels), .. shot.Data.Encode(labels)] : [];
        return (cameraWords, [.. code.Encode(labels), .. data.Encode(labels)], labels, shotWords, actors?.Encode(labels) ?? []);
    }

    private static void EmitFrame(NativeCaveAssembler.Block code, uint previousFrame, string tick, uint count = 0)
    {
        code.Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        if (previousFrame != 0) code.Jal(previousFrame).Nop();
        code.LuiHi("t0", YearOfTheDragonFlyIn.LoadPhase).LoLoad(0x23, "t1", "t0", YearOfTheDragonFlyIn.LoadPhase);
        code.LoLoad(0x23, "t2", "t0", YearOfTheDragonFlyIn.SubAreaWord).LoLoad(0x23, "t3", "t0", YearOfTheDragonFlyIn.Paused);
        // Only the loaded, unpaused main area has all three terms equal to zero.
        code.Addiu("t1", "t1", 1).YOr("t1", "t1", "t2").YOr("t1", "t1", "t3").Sltiu("a0", "t1", 1);
        code.Jal(tick);
        if (count == 0) code.Nop();
        else
        {
            code.Sw("a0", 20, "sp").Lw("t0", 20, "sp").LuiHi("a0", "RescueVoiceData");
            code.Beqz("t0", "RescueFrameOut").LoLoad(0x09, "a0", "a0", "RescueVoiceData");
            code.LuiHi("a1", count).Jal(YearOfTheDragonCompactRescueHud.Draw).LoLoad(0x09, "a1", "a1", count);
        }
        code.Label("RescueFrameOut").Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
    }

    private static Dictionary<string, uint> SceneLabels(NativeCaveAssembler asm)
    {
        Dictionary<string, uint> labels = [];
        foreach (var block in asm.Blocks)
            foreach (var (name, index) in block.Labels) labels.Add(name, block.Address + 4 * (uint)index);
        return labels;
    }

    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(uint at, uint previousFrame,
        string? caption = null, bool voiced = false, bool departureEffects = false, uint departureEntry = 0,
        byte[]? counterArt = null, uint count = 0, byte? localDeparture = null, bool actorSight = false)
    {
        int metadata = voiced ? SceneTail : caption == null ? 0 : DragonRescueCaption.StorageBytes;
        int reserved = StorageBytes(voiced, caption != null);
        bool expandable = actorSight || counterArt != null;
        var scene = Assemble(at, previousFrame, caption, voiced, departureEffects, departureEntry, counterArt, count,
            localDeparture, actorSight, sparx: voiced, faceSpyro: voiced);
        if (voiced && scene.Words.Length * 4 + metadata > reserved)
        {
            var smaller = Assemble(at, previousFrame, caption, voiced, departureEffects, departureEntry, counterArt, count,
                localDeparture, actorSight, sparx: false, faceSpyro: true);
            if (smaller.Words.Length * 4 + metadata <= reserved)
                scene = smaller;
            else
            {
                var smallest = Assemble(at, previousFrame, caption, voiced, departureEffects, departureEntry, counterArt, count,
                    localDeparture, actorSight, sparx: false);
                int original = smallest.Words.Length * 4 + metadata;
                int limit = expandable ? (original + Sector - 1) / Sector * Sector : reserved;
                if (scene.Words.Length * 4 + metadata > limit)
                    scene = smaller.Words.Length * 4 + metadata <= limit ? smaller : smallest;
            }
        }
        int bytes = scene.Words.Length * 4 + metadata;
        if ((!expandable && bytes > reserved) || caption is { Length: >= DragonRescueCaption.StorageBytes })
            throw new InvalidOperationException($"The dragon rescue scene needs {bytes:N0} bytes of {reserved:N0} reserved.");
        return scene;
    }

    private static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Assemble(uint at, uint previousFrame, string? caption,
        bool voiced, bool departureEffects, uint departureEntry, byte[]? counterArt, uint count, byte? localDeparture,
        bool actorSight, bool sparx, bool faceSpyro = false)
    {
        var asm = new NativeCaveAssembler();
        var code = asm.Code("RescueCameraCode");
        var data = asm.Data("RescueCameraStorage");
        code.Word(Magic).Word(previousFrame).Label("RescueFrame");
        EmitFrame(code, previousFrame, caption == null ? "RescueCameraTick" : "RescueSceneTick");
        // The Rev 1 renderer builds this list of active objects before the level update.
        bool crystalOpening = voiced && caption != null;
        // The camera turns Spyro to the dragon once he stands still (SceneFacing): the short scenes have no line to turn
        // him with, and a spoken line can start while he still slides. The smallest spoken form leaves both turns out.
        var host = CameraHost with
        {
            ActorList = actorSight ? ActiveActors : 0,
            CrystalOpeningGameMode = crystalOpening ? YearOfTheDragonFlyIn.Paused : 0,
            Facing = voiced && !faceSpyro ? null : CameraHost.Facing,
        };
        if (!sparx) host = host with { SparxMoby = 0 };
        FixedDragonRescueCamera.Emit(code, data, host, voiced);
        if (caption != null)
            DragonRescueCaption.Emit(code, data, caption, new(YearOfTheDragonFlyIn.DrawCentred, X: 256, Colour: 6,
                PrimitivePointer: 0x8006C744, PrimitiveEnd: YearOfTheDragonScreenText.Environment, LetterBytes: 20, ExtraBytes: 12, SeparateBuffers: true),
                voiced, departureEffects, departureEntry, rescueCounter: counterArt != null);
        if (voiced)
        {
            var voice = VoiceHost(localDeparture);
            if (!faceSpyro) voice = voice with { PlayerHeading = 0 };
            DragonRescueVoiceRuntime.Emit(code, data, voice, cinematicControls: true, conversationShots: true);
            if (departureEffects)
                DragonRescueDeparture.Emit(code, data, DepartureHost);
            if (counterArt != null)
                DragonRescueCounter.Emit(code, data, new(0x8002E994, 6, 0x8004E77C,
                    0x8006C744, YearOfTheDragonScreenText.Environment, SeparateBuffers: true), counterArt, count);
        }

        code.Address = at;
        data.Address = at + (uint)code.Length;
        var labels = SceneLabels(asm);
        return ([.. code.Encode(labels), .. data.Encode(labels)], labels);
    }
}
