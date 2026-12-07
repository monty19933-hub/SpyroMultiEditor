using System.Numerics;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The five shell meshes and their movement at the Sunny Villa hatch.</summary>
internal static class EggHatchFragments
{
    // Class 501 in the Sunny Villa model block. The hatch draws its five still models in slots 8–12.
    private const int ShellSet = 0x1D9C24, FirstPiece = 8, SourceYaw = 61;
    private const float Turn = MathF.Tau / 256;

    private sealed record Flight((int X, int Y, int Z) Origin, (int X, int Y) Velocity,
        (int X, int Y, int Z) Spin, int Lifetime, sbyte[] Lift, int DeflectAt = 0,
        (int X, int Y) DeflectedVelocity = default);

    // 30 Hz motion sampled relative to the hatchling's origin, with launch, bounce and landing.
    private static readonly Flight[] Flights =
    [
        new((10, -1, 515), (16, -6), (3, -3, 1), 42,
            [66, 58, 50, 42, 34, 26, 18, 10, 2, -6, -14, -22, -30, -38, -46, -54, -62, -70, -78, -86, -94,
                38, 30, 22, 14, 6, -2, -10, -18, -26, -34, 8, 0, -8, -5, -7]),
        new((57, -103, 415), (34, -43), (-1, -3, 1), 46,
            [16, 8, 0, -8, -16, -24, -32, -40, -48, -27, 4, -4, -7], 9, (7, 43)),
        new((-96, -84, 379), (-22, -37), (-1, -1, 3), 31,
            [-2, -10, -18, -26, -34, -42, 12, 4, -4, -7, -6, -6, 4, -4, -7], 12, (-16, 18)),
        new((140, -73, 254), (66, -33), (-1, -3, -3), 35,
            [-64, 23, 15, 7, -1, -9, -5, -7, -6, -6, 9, 1, -7], 10, (45, 35)),
        new((-151, 84, 275), (-43, 25), (-3, -3, 1), 44,
            [-54, 18, 10, 2, -6, -6, -6, -6, -6, -6, -6, -6, -6, -6, -6, -6, -6, -6,
                -6, -6, -6, -6, -6, -6, -6, -6, -6, -6, -6, -5, -6, -5, -7]),
    ];

    internal static Spyro1Animation[] Models(YearOfTheDragonModels donor, YearOfTheDragonSpyroModel.Art art)
    {
        return Enumerable.Range(FirstPiece, Flights.Length).Select(index =>
        {
            var piece = YearOfTheDragonSpyroModel.Build(donor, ShellSet, "Sunny Villa shell piece", [new(index, false)],
                ObjectiveCollectibles.EggSize, collision: false, art: art, keepOrigin: true);
            return Spyro1Models.Read(piece.Package).Animations[0];
        }).ToArray();
    }

    internal static Spyro1Model Compact(Spyro1Model pieces) => pieces with
    {
        Animations = pieces.Animations.Select(piece =>
            Spyro2Spyro1Convert.Simpler(pieces with { Animations = [piece] }, 6, keepMotion: true, maxVertices: 8).Animations[0]).ToArray(),
    };

    internal static Spyro1Animation Add(Spyro1Animation body, IReadOnlyList<Spyro1Animation> pieces)
    {
        int offset = body.VertexCount;
        int vertices = offset + pieces.Sum(piece => piece.VertexCount);
        var faces = body.Faces.ToList();
        var frames = body.Frames.Select(frame =>
        {
            var expanded = new (int X, int Y, int Z)[vertices];
            frame.CopyTo(expanded, 0);
            return expanded;
        }).ToArray();

        var toHatchling = Matrix4x4.CreateRotationZ(-SourceYaw * Turn);
        for (int pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++)
        {
            var piece = pieces[pieceIndex];
            var flight = Flights[pieceIndex];
            var centre = Vector3.Zero;
            int z = flight.Origin.Z;
            foreach (var face in piece.Faces)
                faces.Add(face with { Corners = face.Corners.Select(c => c with { Vertex = c.Vertex + offset }).ToArray() });

            for (int key = 0; key < frames.Length; key++)
            {
                int age = Math.Max(0, key - EggHatchAppearance.Lead);
                bool visible = age < flight.Lifetime;
                var rotation = Matrix4x4.Identity;
                if (visible)
                {
                    if (age > 0) z += age <= flight.Lift.Length ? flight.Lift[age - 1] : -6;
                    int first = flight.DeflectAt == 0 ? age : Math.Min(age, flight.DeflectAt);
                    int second = age - first;
                    float x = flight.Origin.X + first * flight.Velocity.X + second * flight.DeflectedVelocity.X;
                    float y = flight.Origin.Y + first * flight.Velocity.Y + second * flight.DeflectedVelocity.Y;
                    centre = Vector3.Transform(new Vector3(x, y, z) * (float)ObjectiveCollectibles.EggSize, toHatchling);
                    rotation = Matrix4x4.CreateRotationX((1 + age * flight.Spin.X) * Turn)
                        * Matrix4x4.CreateRotationY(age * flight.Spin.Y * Turn)
                        * Matrix4x4.CreateRotationZ((age * flight.Spin.Z - 1) * Turn);
                }
                else if (age >= flight.Lifetime + EggHatchAppearance.CompactTicks)
                {
                    // Retain the landing point for the first hidden key so the piece closes there as the frames blend.
                    centre = Vector3.Zero;
                }

                for (int i = 0; i < piece.VertexCount; i++)
                {
                    var (x, y, down) = piece.Frames[0][i];
                    var position = visible ? Vector3.Transform(new Vector3(x, y, -down), rotation) + centre : centre;
                    frames[key][offset + i] = ((int)MathF.Round(position.X), (int)MathF.Round(position.Y), -(int)MathF.Round(position.Z));
                }
            }
            offset += piece.VertexCount;
        }
        return body with { Frames = frames, Faces = faces };
    }
}
