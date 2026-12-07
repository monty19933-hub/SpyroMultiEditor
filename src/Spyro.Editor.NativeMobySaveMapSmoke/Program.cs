using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

if(args.Length==2&&args[0]=="--emit-packaged-core")
{
    string path=Path.GetFullPath(args[1]);
    var context=new System.Runtime.Loader.AssemblyLoadContext("native-save-map-package-check",true);
    var assembly=context.LoadFromAssemblyPath(path);
    var type=assembly.GetType("Spyro.Editor.Core.Exporting.NativeMobySaveMap",true)!;
    var result=(System.Collections.IEnumerable)type.GetMethod("Windows")!.Invoke(null,null)!;
    List<object> emitted=[];
    foreach(object window in result)
    {
        var record=window.GetType();
        emitted.Add(new{address=(uint)record.GetProperty("Address")!.GetValue(window)!,code=Convert.ToHexString((byte[])record.GetProperty("Code")!.GetValue(window)!),sourceSha256=(string)record.GetProperty("SourceSha256")!.GetValue(window)!});
    }
    Console.WriteLine(JsonSerializer.Serialize(new{marker="NATIVE_MOBY_SAVE_MAP_PACKAGED_CORE_OK",moduleSha256=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))),windows=emitted}));
    return;
}

int checks=0;
void Check(bool b,string message){if(!b)throw new InvalidOperationException(message);checks++;}
var windows=NativeMobySaveMap.Windows();
Check(windows[0].Code.Length==384&&windows[1].Code.Length==316,"native owner lengths");
// The game's own routines the save map rewrites are read from the Spyro the Dragon disc named by SPYRO_EDITOR_RETAIL_IMAGE
// (the editor carries none of the game's code); without one the checks that patch them are skipped.
bool game=RetailCode.LoadFromEnvironment();
bool refused;
byte[] Original(uint address,int length,ulong hash)=>RetailCode.Spyro1(address,new RetailBytes(length,hash));
if(game)
{
    byte[] exe=new byte[0x66000];
    Original(0x8003B854,384,0x01827C885F9527AFUL).CopyTo(exe,(int)(NativeMobySaveMap.MarkAddress-UniversalExeBindings.ExeBase));
    Original(0x800142C8,316,0x301924DB19BDFE14UL).CopyTo(exe,(int)(NativeMobySaveMap.ReloadAddress-UniversalExeBindings.ExeBase));
    Original(0x8003B7C0,148,0x54FA3EE8449C8CA6UL).CopyTo(exe,(int)(NativeMobySaveMap.DeleteAddress-UniversalExeBindings.ExeBase));
    Original(0x8001417C,292,0xD206CCC51C587BB2UL).CopyTo(exe,(int)(NativeMobySaveMap.PreInitAddress-UniversalExeBindings.ExeBase));
    Original(0x80038494,136,0x7C71474BABE20865UL).CopyTo(exe,(int)(NativeMobySaveMap.CheckpointQueryAddress-UniversalExeBindings.ExeBase));
    BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan((int)(NativeMobySaveMap.EmptyReloadBranchAddress-UniversalExeBindings.ExeBase)),0x10620046);
    byte[] sourceExe=exe.ToArray();
    byte[] badSecond=sourceExe.ToArray();badSecond[(int)(NativeMobySaveMap.ReloadAddress-UniversalExeBindings.ExeBase)+80]^=1;
    byte[] badSecondBefore=badSecond.ToArray();
    bool rejectedSecond=false;try{NativeMobySaveMap.PatchExe(badSecond);}catch(InvalidDataException){rejectedSecond=true;}
    Check(rejectedSecond&&badSecond.SequenceEqual(badSecondBefore),"all owner preimages validated before any mutation");
    NativeMobySaveMap.PatchExe(exe);byte[] once=exe.ToArray();NativeMobySaveMap.PatchExe(exe);
    Check(exe.SequenceEqual(once),"canonical native hooks idempotent");
    exe[(int)(NativeMobySaveMap.MarkAddress-UniversalExeBindings.ExeBase)+80]^=1;
    refused=false;try{NativeMobySaveMap.PatchExe(exe);}catch(InvalidDataException){refused=true;}Check(refused,"unrecognized native owner rejected");
}
else Console.Error.WriteLine("Save map patch checks skipped: they need the game's own routines (SPYRO_EDITOR_RETAIL_IMAGE).");
uint start=UniversalOverlay.Base,copy=start+0x800;
var bindings=new Dictionary<uint,UniversalExeBinding>{[UniversalExeBindings.UpdateGlobal]=new(UniversalExeBindings.UpdateGlobal,0,0,start),[UniversalExeBindings.InitGlobal]=new(UniversalExeBindings.InitGlobal,0,0,start),[UniversalExeBindings.CopyBufferGlobal]=new(UniversalExeBindings.CopyBufferGlobal,0,0,copy)};
byte[] native=new byte[0x800];var original=new UniversalOverlay(native,bindings);
int[] map=[1,-1,255,0,31,32];
var overlay=NativeMobySaveMap.Append(original,native,start,copy,map);
Check(overlay.CopyBuffer>copy&&overlay.UpdatePointer==copy+12,"mapping resident growth is explicit");
Check(native.SequenceEqual(overlay.Overlay.AsSpan(0,native.Length).ToArray()),"native overlay bytes retained");
byte[] signedNative=new byte[0x800];
uint signedUpdate=start+32;
BinaryPrimitives.WriteUInt32LittleEndian(signedNative.AsSpan(20),UniversalSpecialBehaviors.SignHookMarker);
BinaryPrimitives.WriteUInt32LittleEndian(signedNative.AsSpan(24),UniversalMips.EncodeJ(2,start+64));
var signedMap=NativeMobySaveMap.Append(original,signedNative,signedUpdate,copy,map);
Check(signedMap.Overlay.AsSpan((int)(signedMap.UpdatePointer-start)-12,12).SequenceEqual(signedNative.AsSpan(20,12)),"verified native sign prefix survives mapping wrapper");
BinaryPrimitives.WriteUInt32LittleEndian(signedNative.AsSpan(28),1);
refused=false;try{_=NativeMobySaveMap.Append(original,signedNative,signedUpdate,copy,map);}catch(InvalidDataException){refused=true;}Check(refused,"unverified sign delay refused");
var identity=NativeMobySaveMap.Append(original,native,start,copy,[0,1,2]);
Check(ReferenceEquals(identity.Overlay,native)&&identity.CopyBuffer==copy,"identity layout no-op");
foreach(int[] bad in new[]{new[]{256},new[]{-2},new[]{0,0},Enumerable.Range(0,257).ToArray()})
{refused=false;try{_=NativeMobySaveMap.Append(original,native,start,copy,bad);}catch(InvalidDataException){refused=true;}Check(refused,"invalid map rejected");}
int[] eggMap=Enumerable.Repeat(-1,197).ToArray();eggMap[0]=195;eggMap[196]=197;
var eggOverlay=NativeMobySaveMap.Append(original,native,start,copy,eggMap);
const uint eggAddress=0x800A0000;
byte[] eggCode=UniversalSpecialBehaviors.DragonflyEggUpdateCode(UniversalDragonflyEggs.Variants.Select(v=>v.Class).ToArray(),eggAddress,true);
// Every proof of the game's own code that Create BIN makes over a range the save map rewrites (another level of the same
// game may have installed it) looks through it (OriginalView): 2026-11-29 the Beast Makers / Misty Bog boar's did not, and a
// Random Game's Misty Bog, rebuilt with its boars, was refused once any other level mapped its rows. Read from the sources.
{
    string root=AppContext.BaseDirectory;
    while(!File.Exists(Path.Combine(root,"spyro-level-catalog.json")))root=Path.GetDirectoryName(root)??throw new DirectoryNotFoundException("spyro-level-catalog.json");
    var spans=windows.Select(w=>(Start:w.Address,End:w.Address+(uint)w.Code.Length)).ToList();
    var proof=new System.Text.RegularExpressions.Regex(@"(0x8[0-9A-Fa-f]{7})u?\s*,\s*(?:Length:)?(0x[0-9A-Fa-f]+|\d+)\s*,\s*(?:Sha:)?""[0-9a-f]{64}""|start\s*=\s*(0x8[0-9A-Fa-f]{7})u?\s*;\s*const int length\s*=\s*(0x[0-9A-Fa-f]+|\d+)");
    int proofs=0;List<string> blind=[];
    foreach(string folder in new[]{"Universal","Exporting"})
        foreach(string file in Directory.EnumerateFiles(Path.Combine(root,"src","Spyro.Editor.Core",folder),"*.cs"))
        {
            if(Path.GetFileName(file)=="NativeMobySaveMap.cs")continue;
            string text=File.ReadAllText(file);
            foreach(System.Text.RegularExpressions.Match m in proof.Matches(text))
            {
                string a=m.Groups[1].Success?m.Groups[1].Value:m.Groups[3].Value,n=m.Groups[2].Success?m.Groups[2].Value:m.Groups[4].Value;
                uint at=Convert.ToUInt32(a,16),length=n.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?Convert.ToUInt32(n,16):uint.Parse(n);
                if(!spans.Any(w=>at<w.End&&w.Start<at+length))continue;
                proofs++;
                if(!text.Contains("NativeMobySaveMap.OriginalView(",StringComparison.Ordinal)&&!text.Contains("save-map image",StringComparison.Ordinal))blind.Add($"{Path.GetFileName(file)} 0x{at:X8}+{length}");
            }
        }
    Check(proofs>=4&&blind.Count==0,$"every proof over a range the save map rewrites looks through it ({proofs} proofs; blind: {string.Join(", ",blind)})");
}
if(args.Contains("--emit"))
{
Console.WriteLine(JsonSerializer.Serialize(new{marker="NATIVE_MOBY_SAVE_MAP_EMIT_OK",game,emptySetupAddress=0x800142A0,originalEmptySetup=game?Convert.ToHexString(Original(0x800142A0,40,0xE5D6375A812B5C0DUL)):null,emptyBranchAddress=NativeMobySaveMap.EmptyReloadBranchAddress,emptyBranch=Convert.ToHexString(windows.Single(w=>w.Address==NativeMobySaveMap.EmptyReloadBranchAddress).Code),preInitAddress=NativeMobySaveMap.PreInitAddress,preInit=Convert.ToHexString(NativeMobySaveMap.PreInitRoutine()),originalPreInit=game?Convert.ToHexString(Original(0x8001417C,292,0xD206CCC51C587BB2UL)):null,queryAddress=NativeMobySaveMap.CheckpointQueryAddress,query=Convert.ToHexString(NativeMobySaveMap.CheckpointQueryRoutine()),originalQuery=game?Convert.ToHexString(Original(0x80038494,136,0x7C71474BABE20865UL)):null,deleteAddress=NativeMobySaveMap.DeleteAddress,delete=Convert.ToHexString(NativeMobySaveMap.DeleteRoutine()),originalDelete=game?Convert.ToHexString(Original(0x8003B7C0,148,0x54FA3EE8449C8CA6UL)):null,markAddress=NativeMobySaveMap.MarkAddress,reloadAddress=NativeMobySaveMap.ReloadAddress,mapAddress=NativeMobySaveMap.MapRowAddress,mark=Convert.ToHexString(windows[0].Code),reload=Convert.ToHexString(windows[1].Code),gateway=Convert.ToHexString(NativeMobySaveMap.GatewayRoutine()),overlay=Convert.ToHexString(overlay.Overlay),overlayBase=start,update=overlay.UpdatePointer,copy=overlay.CopyBuffer,map,eggMap,eggAddress,eggCode=Convert.ToHexString(eggCode),eggOverlay=Convert.ToHexString(eggOverlay.Overlay),eggUpdate=eggOverlay.UpdatePointer,classes=UniversalDragonflyEggs.Variants.Select(v=>v.Class).ToArray(),wordCopy=game?Convert.ToHexString(Original(0x80016958,84,0x6DC35CDE9E0544AEUL)):null,originalMark=game?Convert.ToHexString(Original(0x8003B854,384,0x01827C885F9527AFUL)):null,originalReload=game?Convert.ToHexString(Original(0x800142C8,316,0x301924DB19BDFE14UL)):null}));
}
else Console.WriteLine($"NATIVE_MOBY_SAVE_MAP_SOURCE_FREE_OK checks={checks} runtime=false");
