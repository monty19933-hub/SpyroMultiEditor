using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;
if(args.Length!=3||File.Exists(args[2]))throw new ArgumentException("Original USA BIN, catalog ROOT, NEW report");
UniversalSourceLibrary.RequireOriginal(args[0]);var lib=new UniversalSourceLibrary(args[0],LevelCatalog.Load(args[1]));var s=lib.Get("darkpassage");var d=lib.Get("darkhollow");int checks=0;List<object> cases=[];
void Check(bool b,string m){if(!b)throw new Exception(m);checks++;}
void Reject(Action a,string m){try{a();}catch(InvalidDataException){checks++;return;}throw new Exception("Accepted: "+m);}
int Int(byte[] b,int at)=>BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
UniversalComposeResult Compose((LevelDefinition Level,UniversalLevelData Data,UniversalOverlay Overlay) host,IReadOnlyList<UniversalMobyPlacement> ps,IReadOnlyCollection<int>? removed=null)=>UniversalMobyComposer.Compose(host.Level,host.Data.Bytes.ToArray(),host.Overlay.Bytes.ToArray(),lib.Disc.Exe,lib.Get,lib.SharedClasses,UniversalMobyExport.DefaultProtectedVram(args[0],host.Level),ps,removedRows:removed,sharedModelPackage:lib.SharedModelPackage,playerAnimationSource:lib.PlayerAnimations);
int[] rows=Enumerable.Range(0,s.Data.Scene().RowCount).Where(i=>BinaryPrimitives.ReadUInt16LittleEndian(s.Data.Row(i).AsSpan(0x36))==0x35).ToArray();Check(rows.Length==16,"all original35 variants");
int negative=0,positive=0;
foreach(int row in rows){var t=s.Data.CaptureRow("darkpassage",row);int lamp=Int(t.Properties,12);var r=t.Row.ToArray();for(int a=0;a<3;a++)BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(12+4*a),Int(r,12+4*a)+new[]{1000,-2000,300}[a]);r[0x43]=r[0x4A]=255;
 var p=new UniversalMobyPlacement("darkpassage",row,Int(r,12),Int(r,16),Int(r,20),EditorId:"dark-dog-"+row,PersistentSlot:0);
 foreach(int at in Enumerable.Range(4,84).Where(i=>i is not(>=12 and<24)&&i is not(0x43 or 0x46 or 0x4A)&&!UniversalRewardChoice.Allows(t.Row,i,(byte)(r[i]^1)))){var b=r.ToArray();b[at]^=1;Reject(()=>UniversalDarkPassageShapeshifterOwnership.RequirePlacement("darkpassage",s.Data,s.Overlay,t,b),"changed authored state/animation/model/collision");}
 foreach(int at in Enumerable.Range(0,t.Properties.Length)){var b=t.Properties.ToArray();b[at]^=1;Reject(()=>UniversalDarkPassageShapeshifterOwnership.RequirePlacement("darkpassage",s.Data,s.Overlay,t with{Properties=b},r),"changed source props selector/timer");}
 UniversalDarkPassageShapeshifterOwnership.RequirePlacement("darkpassage",s.Data,s.Overlay,t,r);checks++;
 if(lamp>=0){positive++;Check(BinaryPrimitives.ReadUInt16LittleEndian(s.Data.Row(lamp).AsSpan(0x36))==0x7A,"native lantern class7A");Reject(()=>Compose(d,[p]),"foreign positive lamp environment context");var nativeLinked=Compose(s,[p]);Check(nativeLinked.Classes.Single(c=>c.ClassId==0x35).BehaviorImported==false,"native linked context control");continue;}
 negative++;Check(lamp==-1,"exact sentinel");var compose=Compose(d,[p]);Check(compose.Classes.Any(c=>c.ClassId==0x36&&c.DependencyOnly),"ordinary Compose imports unplaced transition36");Check(compose.Behavior.Single(b=>b.SourceLevelKey=="darkpassage").TransitionClassStoreSites.SequenceEqual(new uint[]{0x8007DB18,0x8007DD94,0x8007DEFC}),"all actual transition stores reported");var data=new UniversalLevelData(compose.LevelData);int so=data.Subfiles()[3].Offset;Check(Int(data.Bytes,so+Int(data.Row(compose.NewRowIndices[0]),0)+12)==-1,"actual sentinel preserved");Check(data.Row(compose.NewRowIndices[0])[0x4A]==255,"actual unrestricted visibility");
 var aliasHost=new UniversalLevelData(d.Data.Bytes.ToArray());aliasHost.AppendModel(0x35,s.Data.Package(0x35));aliasHost.AppendModel(0x36,s.Data.Package(0x36));var alias=Compose((d.Level,aliasHost,d.Overlay),[p]);Check(alias.Classes.Single(c=>c.ClassId==0x35).DestinationClassId!=0x35&&alias.Classes.Single(c=>c.ClassId==0x36).DestinationClassId!=0x36,"actual both occupied class aliases");
 foreach(int at in new[]{0x48,0x49,0x3C,0x3D,0x3E,0x4C})Reject(()=>Compose(d,[p with{RowByteOverrides=new Dictionary<int,byte>{{at,(byte)(t.Row[at]^1)}}}]),"actual authored row override");
 var native=Compose(s,[p]);Check(native.Classes.Single(c=>c.ClassId==0x35).BehaviorImported==false&&native.Classes.Single(c=>c.ClassId==0x36).BehaviorImported==false,"native context retains original behavior");
 cases.Add(new{SourceRow=row,Lamp=lamp,compose.Classes,compose.Ram,compose.ParticleDependencies,Alias=alias.Classes,Scope="Static moved placement; gameplay pending"});
}
Check(negative==9&&positive==7,"source variant scope");
{var t=s.Data.CaptureRow("darkpassage",26);var changed=new UniversalLevelData(s.Data.Bytes.ToArray());int so=changed.Subfiles()[3].Offset;BinaryPrimitives.WriteInt32LittleEndian(changed.Bytes.AsSpan(so+Int(changed.Row(19),0)+0x18),99);Reject(()=>UniversalDarkPassageShapeshifterOwnership.RequirePlacement("darkpassage",s.Data,s.Overlay,t,t.Row,changed),"changed native environment ordinal");}

Dictionary<int,int> map=new(){{0x35,509},{0x36,508},{0x9B,507}};int[] classes=[0x35,0x36,0x9B];UniversalAsmPart Part()=>UniversalBehaviorBundleBuilder.BuildPrunedUpdate(s.Overlay,classes,"dog",map).Part;
var part=Part();var sites=UniversalDarkPassageShapeshifterOwnership.Patch(part,"darkpassage",s.Overlay,classes,map,lib.Disc.Exe);Check(sites.Count==3,"scoped store count");
foreach(var (pc,c) in new[]{(0x8007DB10u,0x36),(0x8007DD8Cu,0x36),(0x8007DEF8u,0x35)})Check(part.Items.Single(i=>i.Orig==pc).Word==UniversalMips.EncodeI(9,0,2,map[c]),"exact literal alias preserves opcode/register/delay");
foreach(var item in Part().Items.Where(i=>i.Word!=null).ToArray()){var p=Part();int at=p.Items.FindIndex(i=>i==item);p.Items[at]=item with{Word=item.Word^1};Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(p,"darkpassage",s.Overlay,classes,map,lib.Disc.Exe),"full emitted ownership mutation");}
foreach(string kind in new[]{"reorder","entry","target","duplicate","insert"}){var p=Part();int at=p.Items.FindIndex(i=>i.Orig==0x8007DB10);switch(kind){case "reorder":(p.Items[at],p.Items[at+1])=(p.Items[at+1],p.Items[at]);break;case "entry":p.Tables["newentry"]=[0x8007DB18];break;case "target":p.Items[at+1]=p.Items[at+1] with{Fix=new(UniversalFixKind.Jump,0x8007DB18)};break;case "duplicate":p.Items.Add(p.Items[at]);break;case "insert":p.Items.Insert(at+1,new(UniversalMips.EncodeI(43,19,2,0x36),default,null,null));break;}Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(p,"darkpassage",s.Overlay,classes,map,lib.Disc.Exe),"flow mutation "+kind);}
foreach(var b in s.Overlay.Bindings.Values){var changed=s.Overlay.Bindings.ToDictionary(p=>p.Key,p=>p.Key==b.Global?p.Value with{Value=p.Value.Value+4}:p.Value);Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"darkpassage",new(s.Overlay.Bytes.ToArray(),changed),classes,map,lib.Disc.Exe),"callback identity mutation");}
foreach(uint pc in new uint[]{0x80039398,0x8003ABC0,0x8003B7C0,0x8003AA84,0x80051FEC}){var exe=lib.Disc.Exe.ToArray();exe[pc-UniversalExeBindings.ExeBase]^=1;Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"darkpassage",s.Overlay,classes,map,exe),"native owner mutation");}
var changedData=s.Data.Bytes.ToArray();changedData[^1]^=1;var originalRow=s.Data.CaptureRow("darkpassage",45);Reject(()=>UniversalDarkPassageShapeshifterOwnership.RequirePlacement("darkhollow",new(changedData),s.Overlay,originalRow,originalRow.Row),"changed full source data");
var changedSource=s.Overlay.Bytes.ToArray();changedSource[0x8007DA98-UniversalOverlay.Base]^=1;Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"darkpassage",new(changedSource,s.Overlay.Bindings),classes,map,lib.Disc.Exe),"source branch mutation");Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"unknown",new(changedSource,s.Overlay.Bindings),classes,map,lib.Disc.Exe),"mutated relabeled source owner");
Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"unknown",s.Overlay,classes,map,lib.Disc.Exe),"mislabeled source");Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"darkpassage",s.Overlay,[0x35],map,lib.Disc.Exe),"missing transition handler");var missingChild=map.Where(m=>m.Key!=0x9B).ToDictionary();Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"darkpassage",s.Overlay,classes,missingChild,lib.Disc.Exe),"missing child attack namespace");var missing=map.Where(m=>m.Key!=0x36).ToDictionary();Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Part(),"darkpassage",s.Overlay,classes,missing,lib.Disc.Exe),"missing transition namespace");
Reject(()=>Compose(s,[],new[]{19}),"actual Compose native lantern removal");
var particleCertificate=UniversalDarkPassageProjectileParticles.Capture("darkpassage","darkhollow",s.Data,s.Overlay,d.Overlay,lib.Disc.Exe);
var particleCertificates=new Dictionary<string,UniversalDarkPassageProjectileParticleCertificate>{{"darkpassage",particleCertificate}};
UniversalOwnedParticleCertificate[] particleOwners=particleCertificate.OwnedDispatcher is {} particleOwner?[particleOwner]:[];
foreach(var maps in new[]{map,new Dictionary<int,int>{{0x35,0x35},{0x36,0x36},{0x9B,0x9B}}}){var bundle=UniversalBehaviorBundleBuilder.Build(d.Overlay,[("darkpassage",s.Overlay,(IReadOnlyList<int>)classes)],0x80090000,classMaps:new Dictionary<string,IReadOnlyDictionary<int,int>>{{"darkpassage",maps}},nativeExecutable:lib.Disc.Exe,ownedParticles:particleOwners,darkProjectileParticles:particleCertificates);Check(bundle.Sources.Single().TransitionClassStoreSites.Count==3,"raw Bundle identity/alias");Reject(()=>UniversalBehaviorBundleBuilder.Build(d.Overlay,[("unknown",s.Overlay,(IReadOnlyList<int>)classes)],0x80090000,classMaps:new Dictionary<string,IReadOnlyDictionary<int,int>>{{"unknown",maps}},nativeExecutable:lib.Disc.Exe),"raw mislabeled identity/alias");Reject(()=>UniversalBehaviorBundleBuilder.Build(d.Overlay,[("unknown",new UniversalOverlay(changedSource,s.Overlay.Bindings),(IReadOnlyList<int>)classes)],0x80090000,classMaps:new Dictionary<string,IReadOnlyDictionary<int,int>>{{"unknown",maps}},nativeExecutable:lib.Disc.Exe),"raw mutated mislabeled identity/alias");Reject(()=>UniversalBehaviorBundleBuilder.Build(d.Overlay,[("darkpassage",s.Overlay,(IReadOnlyList<int>)new[]{0x35})],0x80090000,classMaps:new Dictionary<string,IReadOnlyDictionary<int,int>>{{"darkpassage",maps}},nativeExecutable:lib.Disc.Exe),"raw missing handler even identity");}
foreach(int lamp in new[]{19,20,23,25,37,68}){Reject(()=>UniversalDarkPassageShapeshifterOwnership.RequireNativeRemoval("darkpassage",s.Data,s.Data,s.Overlay,new HashSet<int>{lamp}),"remove linked native lantern");var affected=rows.Where(r=>Int(s.Data.CaptureRow("darkpassage",r).Properties,12)==lamp).ToHashSet();affected.Add(lamp);UniversalDarkPassageShapeshifterOwnership.RequireNativeRemoval("darkpassage",s.Data,s.Data,s.Overlay,affected);checks++;}
foreach(string kind in new[]{"class","index"}){var changed=new UniversalLevelData(s.Data.Bytes.ToArray());if(kind=="class")changed.SetRowClass(26,1);else{int so=changed.Subfiles()[3].Offset;BinaryPrimitives.WriteInt32LittleEndian(changed.Bytes.AsSpan(so+Int(changed.Row(26),0)+12),-1);}Reject(()=>UniversalDarkPassageShapeshifterOwnership.RequireNativeRemoval("darkpassage",changed,s.Data,s.Overlay,new HashSet<int>{19}),"hide native selector");}

// The dog (0x32 a puppy, 0x33 a devil dog): the same rule. First, every place in the 35 levels' code where an object writes its
// own class number as a constant: only the turtle's and the dog's three each (the flights' things have rules of their own).
{
 var catalog=LevelCatalog.Load(args[1]);SortedSet<string> found=[];
 foreach(var level in catalog.Levels){
  UniversalOverlay o;try{o=lib.Get(level.Key).Overlay;}catch(Exception e) when(e is InvalidDataException or KeyNotFoundException or ArgumentException or InvalidOperationException){continue;}
  if(level.Key.EndsWith("flight",StringComparison.OrdinalIgnoreCase))continue;
  for(int i=0;i+4<=o.Bytes.Length;i+=4){
   uint w=o.Word(UniversalOverlay.Base+(uint)i);if(w>>26!=41||(w&0xFFFF)!=0x36)continue;int rt=(int)(w>>16&31);
   for(int j=i-4;j>i-100&&j>=0;j-=4){uint v=o.Word(UniversalOverlay.Base+(uint)j);int op=(int)(v>>26);
    if(op is 9 or 13&&(v>>16&31)==rt&&(v>>21&31)==0){found.Add($"{level.Key} {UniversalOverlay.Base+i:X8} {v&0xFFFF:X}");break;}
    if((op is 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15||op is >=32 and<40)&&(v>>16&31)==rt||op==0&&(v>>11&31)==rt)break;}
  }
 }
 var known=UniversalDarkPassageShapeshifterOwnership.TurtleForms.Concat(UniversalDarkPassageShapeshifterOwnership.PuppyForms).Select(f=>$"darkpassage {f.Store:X8} {f.Class:X}").ToHashSet();
 Check(found.SetEquals(known),"the changes of form in the levels' code are the turtle's and the dog's: "+string.Join(", ",found.Except(known).Concat(known.Except(found))));
}
{
 int[] dogs=Enumerable.Range(0,s.Data.Scene().RowCount).Where(i=>BinaryPrimitives.ReadUInt16LittleEndian(s.Data.Row(i).AsSpan(0x36))==0x32).ToArray();Check(dogs.Length==30,"all thirty dogs");
 foreach(int row in dogs){
  var r=s.Data.Row(row);var p=new UniversalMobyPlacement("darkpassage",row,Int(r,12)+1000,Int(r,16)-2000,Int(r,20)+300,EditorId:"puppy-"+row,PersistentSlot:0);
  var compose=Compose(d,[p]);var form=compose.Classes.SingleOrDefault(c=>c.ClassId==0x33);
  Check(form is {DependencyOnly:true}&&compose.Classes.Single(c=>c.ClassId==0x32).DependencyOnly==false,"a dog in another level brings the devil dog's model and code");
  Check(compose.Behavior.Single(b=>b.SourceLevelKey=="darkpassage").TransitionClassStoreSites.SequenceEqual([0x8007CA1Cu,0x8007D158u,0x8007D37Cu]),"its three changes of form are written for that level");
 }
 var host=new UniversalLevelData(d.Data.Bytes.ToArray());host.AppendModel(0x32,s.Data.Package(0x32));host.AppendModel(0x33,s.Data.Package(0x33));
 var row0=s.Data.Row(dogs[0]);var taken=Compose((d.Level,host,d.Overlay),[new("darkpassage",dogs[0],Int(row0,12)+1000,Int(row0,16)-2000,Int(row0,20)+300,EditorId:"puppy-taken",PersistentSlot:0)]);
 Check(taken.Classes.Single(c=>c.ClassId==0x32).DestinationClassId!=taken.Classes.Single(c=>c.ClassId==0x33).DestinationClassId,"both forms keep a number of their own where theirs are taken");
 var home=Compose(s,[new("darkpassage",dogs[0],Int(row0,12)+1000,Int(row0,16)-2000,Int(row0,20)+300,EditorId:"puppy-home",PersistentSlot:0)]);
 Check(home.Classes.Single(c=>c.ClassId==0x32).BehaviorImported==false,"in its own level the dog keeps the level's code");
 Dictionary<int,int> forms=new(){{0x32,509},{0x33,508}};UniversalAsmPart Dog()=>UniversalBehaviorBundleBuilder.BuildPrunedUpdate(s.Overlay,[0x32,0x33],"puppy",forms).Part;
 var body=Dog();var stores=UniversalDarkPassageShapeshifterOwnership.Patch(body,"darkpassage",s.Overlay,[0x32,0x33],forms,lib.Disc.Exe);Check(stores.Count==3,"three stores");
 foreach(var (producer,store,c) in UniversalDarkPassageShapeshifterOwnership.PuppyForms)
  Check(body.Items.Single(i=>i.Orig==producer).Word==UniversalMips.EncodeI(9,0,2,forms[c])&&body.Items.Single(i=>i.Orig==store).ClassReadOwned,"each change of form writes the level's own number");
 Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Dog(),"darkpassage",s.Overlay,[0x32],forms,lib.Disc.Exe),"a dog without its other form");
 Reject(()=>UniversalDarkPassageShapeshifterOwnership.Patch(Dog(),"darkpassage",s.Overlay,[0x32,0x33],new Dictionary<int,int>{{0x32,509},{0x33,509}},lib.Disc.Exe),"both forms under one number");
}
File.WriteAllText(args[2],JsonSerializer.Serialize(new{Marker="DARK_PASSAGE_DOG_TRANSITION_OWNERSHIP_OK",Checks=checks,NegativeVariants=negative,LinkedVariantsRefused=positive,Cases=cases,Runtime="pending",ParticleScope="Certified trail1/impact13 ownership for DarkHollow; collection stars are separate"},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("DARK_PASSAGE_DOG_TRANSITION_OWNERSHIP_OK checks="+checks);
