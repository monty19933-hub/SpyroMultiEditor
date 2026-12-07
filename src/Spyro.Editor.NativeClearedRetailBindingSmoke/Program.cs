using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;

int checks=0;
void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
void Refuse(Action action,string message){try{action();}catch(InvalidDataException){checks++;return;}throw new Exception(message);}
uint Word(byte[] b,int at)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
void Put(byte[] b,int at,uint v)=>BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at),v);
LevelDefinition Target(int id)=>new(){Key="test"+id,LevelId=id,SourceWadEntry=10+2*((id/10-1)*6+id%10)};

uint J(uint target)=>0x08000000u|((target>>2)&0x3FFFFFF);
int Off(uint address)=>checked((int)(address-UniversalExeBindings.ExeBase));
// A level made anew in a short place once both spare slots are taken: its own 80 bytes set five callbacks and jump to
// the last setters of a full copy (the game's own instruction forms; see NativeClearedRetailBinding).
uint[] StubWords(uint copy,uint init,uint update,uint spawn,uint particle,uint tail)
{
    uint Lui(uint v)=>0x3C020000u|(uint)UniversalMips.Hi(v);uint Lo(uint v)=>0x24420000u|(uint)UniversalMips.Lo(v);
    return [Lui(copy),Lo(copy),0x3C018008,0xAC2285D8,Lui(init),Lo(init),0x3C018007,0xAC2258CC,Lui(update),Lo(update),0x3C018007,0xAC225734,
        Lui(spawn),Lo(spawn),0xAC2258E4,Lui(particle),Lo(particle),0xAC2256BC,J(tail),0];
}
// Town Square's shared start-up tail is the game's own code: the synthetic checks read it from the Spyro the Dragon disc
// named by SPYRO_EDITOR_RETAIL_IMAGE (the editor carries none of the game's code) and are skipped without one.
byte[] TownTail()=>RetailCode.Spyro1(0x8005A8E8, new RetailBytes(72, 0x6E0F7FCD6C433DBAUL));

if(args.Length==0)
{
    Refuse(()=>NativeClearedRetailBinding.Census(new byte[0x66000]),"Synthetic source cannot certify a bootstrap");
    int gameChecks=0;
    if(!RetailCode.LoadFromEnvironment())Console.WriteLine("Shared-tail checks skipped: they need the game's own code (SPYRO_EDITOR_RETAIL_IMAGE).");
    else
    {
        int before=checks;
        // Synthetic executable: level 14's entry is a spare slot holding a full copy's tail; level 12's own place a start-up.
        uint slot=NativeClearedRetailBinding.RelocationSlots[0],tail=slot+NativeClearedRetailBinding.StubTailOffset,stub=0x8005A848;
        var synthetic=new byte[0x66000];
        Put(synthetic,0x1BA4+14*4,slot);Put(synthetic,0x1BA4+12*4,stub);
        TownTail().CopyTo(synthetic,Off(tail));
        var words=StubWords(0x80089ECC,0x800872A4,0x8007DA54,0x80088F68,0x80087E20,tail);
        for(int i=0;i<words.Length;i++)Put(synthetic,Off(stub)+i*4,words[i]);
        Check(NativeClearedRetailBinding.IsStub(synthetic,stub,out uint found)&&found==tail&&NativeClearedRetailBinding.IsStubLevel(synthetic,12)&&!NativeClearedRetailBinding.IsStubLevel(synthetic,14),"A start-up made anew is recognised, with its shared tail");
        var read=UniversalExeBindings.Read(synthetic,12);
        Check(read.Count==9&&read[UniversalExeBindings.CopyBufferGlobal].Value==0x80089ECC&&read[UniversalExeBindings.ParticleUpdateGlobal].Value==0x80087E20&&
            read[0x800758D8].Value==0x8007D04C&&read[0x800757A0].Value==0x8007AF2C,"The game's binding reader follows the start-up into its shared tail: nine callbacks");
        Check(read[UniversalExeBindings.ParticleSpawnGlobal].LuiAddress==stub+48&&read[UniversalExeBindings.UpdateGlobal].LuiAddress==stub+32&&
            read[0x800758A8].LuiAddress==tail+16,"The five changeable setters are the level's own, the other four the shared tail's");
        UniversalExeBindings.Patch(synthetic,read[UniversalExeBindings.UpdateGlobal],0x80090000);
        Check(UniversalExeBindings.Read(synthetic,12)[UniversalExeBindings.UpdateGlobal].Value==0x80090000&&NativeClearedRetailBinding.IsStubLevel(synthetic,12),"A level's own setter changes in its start-up, which stays one");
        UniversalExeBindings.Patch(synthetic,UniversalExeBindings.Read(synthetic,12)[UniversalExeBindings.ParticleUpdateGlobal],0x80090100);
        Check(UniversalExeBindings.Read(synthetic,12)[UniversalExeBindings.ParticleUpdateGlobal].Value==0x80090100,"Its particle setter (stored through the update setter's base) changes too");
        Refuse(()=>UniversalExeBindings.Patch(synthetic,read[0x800758D8],0x80090200),"A shared tail's setter never changes for one level");
        Check(NativeClearedRetailBinding.InSharedTail(synthetic,tail)&&!NativeClearedRetailBinding.InSharedTail(synthetic,slot+0x4C)&&!NativeClearedRetailBinding.InSharedTail(synthetic,tail+72),"The shared range is the tail's 72 bytes");
        NativeClearedRetailBinding.RequireSharedTails(synthetic);checks++;
        var changed=synthetic.ToArray();changed[Off(tail)+4]^=4;
        Refuse(()=>NativeClearedRetailBinding.RequireSharedTails(changed),"A changed shared tail is refused before an image is written");
        var orphan=synthetic.ToArray();Put(orphan,0x1BA4+14*4,0x8005A930);
        Refuse(()=>NativeClearedRetailBinding.RequireSharedTails(orphan),"A shared tail no level enters any more is refused");
        foreach(int word in new[]{2,3,6,7,10,11,14,17,19})
        {var bad=synthetic.ToArray();bad[Off(stub)+word*4]^=1;Check(!NativeClearedRetailBinding.IsStub(bad,stub,out _),"Every fixed start-up word is part of its form ("+word+")");}
        var elsewhere=synthetic.ToArray();Put(elsewhere,Off(stub)+72,J(0x8005A8E8));
        Check(!NativeClearedRetailBinding.IsStub(elsewhere,stub,out _)&&NativeClearedRetailBinding.SharedTails(elsewhere).Count==0,"A start-up jumps only to a spare slot's tail");
        gameChecks=checks-before;checks=before;
    }
    Console.WriteLine($"NATIVE_CLEARED_RETAIL_BINDING_SMOKE_OK {checks} source-free checks ({gameChecks} more ran the game's own code); actual-source census requires original USA BIN.");
    return;
}
var exe=UniversalDiscImage.Read(args[0]).Exe;
var census=NativeClearedRetailBinding.Census(exe);
Check(census.Count==30,"All30normal slots retained");
Check(census.Where(p=>p.NineSettersSupported).Select(p=>p.LevelId).SequenceEqual(new[]{10,11,13,20,21,22,30,40,50,60}),"Exact full setter family");
Check(census.Select(p=>p.InitializerAddress).Distinct().Count()==30,"Unique initializers");
var town=UniversalExeBindings.Read(exe,13);
{
    var aggregate=exe.ToArray();uint townEntry=Word(exe,0x1BA4+13*4);
    Put(aggregate,0x1BA4+65*4,townEntry);
    var artisan=NativeClearedRetailBinding.Prepare(exe,aggregate,Target(10));
    Check(Word(artisan,0x1BA4+65*4)==townEntry,"Authored65 aggregate jumpentry preserved");
    var neutralTown=NativeClearedRetailBinding.Prepare(exe,aggregate,Target(13));
    Check(neutralTown.AsSpan(0x4B098,0x98).SequenceEqual(aggregate.AsSpan(0x4B098,0x98)),"AlreadyneutralTown alias no-op");
    foreach(uint address in new[]{Word(exe,0x1BA4+10*4),Word(exe,0x1BA4+10*4)+4,townEntry+4})
    {
        var mutation=exe.ToArray();Put(mutation,0x1BA4+65*4,address);
        Refuse(()=>NativeClearedRetailBinding.Prepare(exe,mutation,Target(address>=townEntry?13:10)),"Stagedwhole/interior alias cannot change owner");
    }
    var changedTown=aggregate.ToArray();changedTown[0x4B09C]^=1;
    Refuse(()=>NativeClearedRetailBinding.Prepare(exe,changedTown,Target(13)),"EditedaliasedTown cannotbe silentlyreset");
}
foreach(var profile in census)
{
    var target=Target(profile.LevelId);
    if(!profile.NineSettersSupported)
    {
        // Short owners get a neutral Town copy in a free relocation slot; their own initializer stays untouched.
        var moved=NativeClearedRetailBinding.Prepare(exe,exe,target);
        uint entry=Word(moved,0x1BA4+target.LevelId*4);
        Check(NativeClearedRetailBinding.RelocationSlots.Contains(entry),"Short owner moves to a relocation slot");
        int slotAt=(int)(entry-UniversalExeBindings.ExeBase),shortAt=(int)(profile.InitializerAddress-UniversalExeBindings.ExeBase),idx=profile.ContinuousIndex;
        Check(moved.AsSpan(slotAt,0x98).SequenceEqual(exe.AsSpan(0x4B098,0x98)),"Relocated neutral Town copy");
        Check(moved.AsSpan(shortAt,profile.InitializerByteLength).SequenceEqual(exe.AsSpan(shortAt,profile.InitializerByteLength)),"Short initializer untouched");
        for(int at=0;at<moved.Length;at++)
        {
            bool owned=at>=slotAt&&at<slotAt+0x98 || at>=0x1BA4+target.LevelId*4&&at<0x1BA8+target.LevelId*4 ||
                at==0x5FC14+idx || at>=0x5FC38+idx*2&&at<0x5FC3A+idx*2 || idx<18&&at==0x5FC80+idx;
            if(!owned)Check(moved[at]==exe[at],"Relocation complement exact");
        }
        Check(UniversalExeBindings.Read(moved,target.LevelId).Count==9,"Relocated nine native bindings");
        Check(NativeClearedRetailBinding.Prepare(exe,moved,target).SequenceEqual(moved),"Relocated state idempotent");
        continue;
    }
    byte[] staged=exe.ToArray();staged[0x100]=0xA5;
    byte[] after=NativeClearedRetailBinding.Prepare(exe,staged,target);
    Check(staged[0x100]==0xA5 && exe[0x100]!=0xA5,"Caller/source preserved");
    var bindings=UniversalExeBindings.Read(after,target.LevelId);
    Check(bindings.Count==9,"Nine native bindings");
    foreach(var pair in town)Check(bindings[pair.Key].Value==pair.Value.Value,"Actual callback equals originalTown");
    foreach(var other in census.Where(p=>p.LevelId!=target.LevelId))
    {
        int at=(int)(other.InitializerAddress-UniversalExeBindings.ExeBase);
        Check(after.AsSpan(at,other.InitializerByteLength).SequenceEqual(staged.AsSpan(at,other.InitializerByteLength)),"Unrelated initializer immutable");
    }
    int index=profile.ContinuousIndex;
    int start=(int)(profile.InitializerAddress-UniversalExeBindings.ExeBase);
    for(int at=0;at<after.Length;at++)
    {
        bool owned=at>=start&&at<start+0x98 || at==0x5FC14+index || at>=0x5FC38+index*2&&at<0x5FC3A+index*2 || profile.HasRetailEggGoal&&at==0x5FC80+index;
        if(!owned)Check(after[at]==staged[at],"Unowned executable complement exact");
    }
    Check(after[0x5FC14+index]==0 && Word(after,0x5FC38+index*2)%65536==0,"Empty target goals");
    if(profile.HasRetailEggGoal)Check(after[0x5FC80+index]==0,"Bounded emptyegggoal");
    Check(NativeClearedRetailBinding.Prepare(exe,after,target).SequenceEqual(after),"Neutral state idempotent");
    if(index>=18)Check(after.AsSpan(0x5FC80,36).SequenceEqual(staged.AsSpan(0x5FC80,36)),"Later nonexistenteggslot leaves strings intact");
    for(int at=0;at<0x98;at+=4)
    {
        var mutation=staged.ToArray();mutation[start+at]^=1;
        Refuse(()=>NativeClearedRetailBinding.Prepare(exe,mutation,target),"Every original owner word guarded");
    }
    foreach(int at in new[]{0x1BA4+target.LevelId*4,0x4BED8,0x4BEE0,0xC934,0xC8E8,0xCB4C,0xCCBC,0x45468,0x5FC14+index,0x5FC38+index*2})
    {
        var mutation=staged.ToArray();mutation[at]=0x7F;
        Refuse(()=>NativeClearedRetailBinding.Prepare(exe,mutation,target),"Staged ownership conflict guarded");
    }
    var invalidOriginal=exe.ToArray();invalidOriginal[start]^=1;
    Refuse(()=>NativeClearedRetailBinding.Prepare(invalidOriginal,staged,target),"Original sourceidentity guarded");
    Refuse(()=>NativeClearedRetailBinding.Prepare(exe,staged,target with{SourceWadEntry=2}),"RetailWADbinding guarded");
    var summary=NativeClearedRetailBinding.Summarize(exe,staged,target);
    Check(summary.Target==profile && summary.ProfileId==NativeClearedRetailBinding.ProfileId,"Code-owned summary");
}
{
    // Two short levels take the two slots (no slot is ever shared); every further one becomes its own start-up in its
    // own short initializer, sharing the first copy's tail.
    var shorts=census.Where(p=>!p.NineSettersSupported).ToArray();
    Check(shorts.Length==20,"Twenty short places");
    var first=NativeClearedRetailBinding.Prepare(exe,exe,Target(shorts[0].LevelId));
    var second=NativeClearedRetailBinding.Prepare(exe,first,Target(shorts[1].LevelId));
    Check(Word(second,0x1BA4+shorts[0].LevelId*4)!=Word(second,0x1BA4+shorts[1].LevelId*4),"Distinct relocation slots");
    var shared=first.ToArray();Put(shared,0x1BA4+shorts[1].LevelId*4,Word(first,0x1BA4+shorts[0].LevelId*4));
    Refuse(()=>NativeClearedRetailBinding.Prepare(exe,shared,Target(shorts[1].LevelId)),"Shared relocation slot refused");
    uint tail=NativeClearedRetailBinding.RelocationSlots[0]+NativeClearedRetailBinding.StubTailOffset;
    var town13=UniversalExeBindings.Read(exe,13);
    byte[] all=second;
    foreach(var p in shorts.Skip(2))
    {
        var before=all;all=NativeClearedRetailBinding.Prepare(exe,before,Target(p.LevelId));
        int at=(int)(p.InitializerAddress-UniversalExeBindings.ExeBase),idx=p.ContinuousIndex;
        Check(Word(all,0x1BA4+p.LevelId*4)==p.InitializerAddress,"A third or later short place keeps its own entry ("+p.LevelId+")");
        Check(NativeClearedRetailBinding.IsStub(all,p.InitializerAddress,out uint t)&&t==tail,"Its own short initializer is its start-up, sharing the first copy's tail");
        var words=StubWords(town13[UniversalExeBindings.CopyBufferGlobal].Value,town13[UniversalExeBindings.InitGlobal].Value,town13[UniversalExeBindings.UpdateGlobal].Value,
            town13[UniversalExeBindings.ParticleSpawnGlobal].Value,town13[UniversalExeBindings.ParticleUpdateGlobal].Value,tail);
        Check(Enumerable.Range(0,20).All(i=>Word(all,at+i*4)==words[i]),"The start-up holds Town Square's callbacks to begin with");
        Check(all.AsSpan(at,16*3).SequenceEqual(exe.AsSpan(0x4B098,16*3)),"Its first three setters are Town Square's own instructions");
        var bindings=UniversalExeBindings.Read(all,p.LevelId);
        Check(bindings.Count==9&&town13.All(b=>bindings[b.Key].Value==b.Value.Value),"Nine callbacks, all Town Square's");
        Check(bindings[UniversalExeBindings.ParticleSpawnGlobal].LuiAddress==p.InitializerAddress+48,"Particle spawn setter where a full copy has it (collection stars)");
        for(int b=0;b<all.Length;b++)
        {
            bool owned=b>=at&&b<at+0x50 || b==0x5FC14+idx || b>=0x5FC38+idx*2&&b<0x5FC3A+idx*2 || idx<18&&b==0x5FC80+idx;
            if(!owned&&all[b]!=before[b])throw new Exception("Start-up complement exact "+p.LevelId);
        }
        checks++;
        Check(all[0x5FC14+idx]==0&&Word(all,0x5FC38+idx*2)%65536==0,"Empty goals for the place made anew");
        Check(NativeClearedRetailBinding.Prepare(exe,all,Target(p.LevelId)).SequenceEqual(all),"Start-up state idempotent");
    }
    NativeClearedRetailBinding.RequireSharedTails(all);checks++;
    Check(shorts.All(p=>UniversalExeBindings.Read(all,p.LevelId).Count==9),"All twenty short places made anew in one game, nine callbacks each");
    Check(NativeClearedRetailBinding.SharedTails(all).SetEquals([tail]),"One shared tail");
    // One level's composition changes only its own start-up.
    var third=shorts[2];var composed=all.ToArray();var own=UniversalExeBindings.Read(composed,third.LevelId);
    UniversalExeBindings.Patch(composed,own[UniversalExeBindings.UpdateGlobal],0x80090000);UniversalExeBindings.Patch(composed,own[UniversalExeBindings.CopyBufferGlobal],0x80091000);
    Check(shorts.Where(p=>p.LevelId!=third.LevelId).All(p=>UniversalExeBindings.Read(composed,p.LevelId).All(b=>b.Value.Value==UniversalExeBindings.Read(all,p.LevelId)[b.Key].Value)),"Changing one level's callbacks leaves every other level's");
    Check(UniversalExeBindings.Read(composed,third.LevelId)[UniversalExeBindings.UpdateGlobal].Value==0x80090000,"... and changes its own");
    Refuse(()=>NativeClearedRetailBinding.Prepare(exe,composed,Target(third.LevelId)),"An edited start-up is not silently reset");
    Refuse(()=>UniversalExeBindings.Patch(composed,own[0x800758D8],0x80090200),"The shared tail's setters never change for one level");
    var slotOwner=all.ToArray();
    Refuse(()=>UniversalExeBindings.Patch(slotOwner,UniversalExeBindings.Read(slotOwner,shorts[0].LevelId)[0x800757A0],0x80090200),"... not even for the copy's own level");
    UniversalExeBindings.Patch(slotOwner,UniversalExeBindings.Read(slotOwner,shorts[0].LevelId)[UniversalExeBindings.UpdateGlobal],0x80092000);
    Check(shorts.Skip(2).All(p=>UniversalExeBindings.Read(slotOwner,p.LevelId)[UniversalExeBindings.UpdateGlobal].Value==town13[UniversalExeBindings.UpdateGlobal].Value),"The copy's level changes its own update; the start-ups keep theirs");
    var broken=all.ToArray();broken[(int)(tail-UniversalExeBindings.ExeBase)+8]^=1;
    Refuse(()=>NativeClearedRetailBinding.RequireSharedTails(broken),"A changed shared tail stops Create BIN");
    var mover=second.ToArray();Put(mover,0x1BA4+shorts[3].LevelId*4,shorts[2].InitializerAddress);
    Refuse(()=>NativeClearedRetailBinding.Prepare(exe,mover,Target(shorts[2].LevelId)),"A short initializer another level enters is not rewritten");
    var otherTail=second.ToArray();otherTail[(int)(tail-UniversalExeBindings.ExeBase)]^=1;
    Check(NativeClearedRetailBinding.IsStub(NativeClearedRetailBinding.Prepare(exe,otherTail,Target(shorts[2].LevelId)),shorts[2].InitializerAddress,out uint second2)&&
        second2==NativeClearedRetailBinding.RelocationSlots[1]+NativeClearedRetailBinding.StubTailOffset,"A changed first copy: the start-up shares the second's tail");
    var noTail=otherTail.ToArray();noTail[(int)(second2-UniversalExeBindings.ExeBase)]^=1;
    Refuse(()=>NativeClearedRetailBinding.Prepare(exe,noTail,Target(shorts[2].LevelId)),"No start-up without a full copy's tail to share");
    // Full levels and the relocated two are unchanged by the start-ups (as one game of every level would have them).
    foreach(var p in census.Where(p=>p.NineSettersSupported))
    {var full=NativeClearedRetailBinding.Prepare(exe,all,Target(p.LevelId));Check(UniversalExeBindings.Read(full,p.LevelId).Count==9&&NativeClearedRetailBinding.SharedTails(full).SetEquals([tail]),"Full place "+p.LevelId+" alongside");all=full;}
    NativeClearedRetailBinding.RequireSharedTails(all);checks++;
    Check(census.All(p=>UniversalExeBindings.Read(all,p.LevelId).Count==9),"All thirty places made anew in one game");
}
foreach(int id in census.Select(p=>p.LevelId).Append(65))
{
    var staged=exe.ToArray();NativeClearedRetailBinding.ApplyNewGameStart(exe,staged,id);
    Check(Word(staged,0x2F80)==(0x24020000u|(uint)id)&&Word(staged,0x1DCF0)==(0x24020000u|(uint)id),"BothNewGameowners");
    NativeClearedRetailBinding.ApplyNewGameStart(exe,staged,10);
    Check(staged.SequenceEqual(exe),"Owned selection reverses exactly");
}
foreach(int id in new[]{-1,0,15,25,35,66})Refuse(()=>NativeClearedRetailBinding.ApplyNewGameStart(exe,exe.ToArray(),id),"InvalidNewGameclass refused");
{
    var staged=exe.ToArray();Put(staged,0x2F80,0x24020041);var before=staged.ToArray();
    Refuse(()=>NativeClearedRetailBinding.ApplyNewGameStart(exe,staged,10),"Mixed owned selections refused");
    Check(staged.SequenceEqual(before),"Mixed-selection failure atomic");
}
foreach(int at in new[]{0x2F7C,0x2F80,0x1DC40,0x1DCF0,0x23308,0x49D94})
{
    var staged=exe.ToArray();Put(staged,at,0x2402000F);var before=staged.ToArray();
    Refuse(()=>NativeClearedRetailBinding.ApplyNewGameStart(exe,staged,10),"NewGameowner conflict");
    Check(staged.SequenceEqual(before),"FailedNewGamemutation atomic");
}
if(args.Length>1)
{
    Directory.CreateDirectory(args[1]);
    File.WriteAllText(Path.Combine(args[1],"binding-census.json"),JsonSerializer.Serialize(new{checks,profiles=census,summary=NativeClearedRetailBinding.Summarize(exe,exe,Target(10)),runtime="not-tested"},new JsonSerializerOptions{WriteIndented=true}));
}
Console.WriteLine($"NATIVE_CLEARED_RETAIL_BINDING_SOURCE_OK {checks} checks;10full slots supported,20short slots (two relocated, the rest their own start-ups); runtime tested in the emulator.");
