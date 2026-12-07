#!/usr/bin/env python3
"""Execute exact native integer queue producers with strict owner bounds.
No emulator, BIOS, card, or image writes. Usage: USA_OR_CANDIDATE_BIN REPORT_JSON.
"""
import hashlib,json,struct,sys
from pathlib import Path
from SpyroEggScalarMips import Scalar,require
source,report=map(Path,sys.argv[1:3])
def u32(b,o):return struct.unpack_from('<I',b,o)[0]
with source.open('rb') as f:
    def sector(lba):f.seek(lba*2352+24);return f.read(2048)
    root=sector(u32(sector(16),158));at=0;owner=None
    while root[at]:
        row=root[at:at+root[at]]
        if row[33:33+row[32]]==b'SCUS_942.28;1':owner=(u32(row,2),u32(row,10))
        at+=len(row)
    require(owner is not None and owner[1]==0x66000,'Exact executable directory owner')
    exe=b''.join(sector(owner[0]+i) for i in range(owner[1]//2048))
# The game's own code is read from the disc given (no copy of it is kept here, 2026-12-06): address: (length, SHA-256).
spans={0x80025BA4:(8,'87bcd1ad328173214c3831b5c227917360e5be30348ecda1567aaf7bad9d9851'),
       0x800261A4:(4,'b519b358226cd4831bf0cffdaa015effdf6f6dfb41ab25103dfcc223d9da5cec'),
       0x800272D4:(60,'d09ba2d050d6ca1b5b5943c72d7fe137dec60fff90aee9989c6d9a518213bfe9'),
       0x8002768C:(4,'8ea1bd55821f72ceda83f3946af98b06a838410c37488c859e14f66a79a7ddfe'),
       0x800267F0:(12,'841c664bbb6947474c8a2e858fc21b23c2bf73b75aa3983eb2a88d3cd883ea4c'),
       0x80026B78:(44,'939180c65b8b63dd78bbeebeb52f723c9e541f0ddf079e2a12455b5a7fbacd3c'),
       0x80026398:(40,'15640dd376bb6080757b2e5745de06a4754d6e6ab96e2da6dbe88b37329ce09a')}
code={}
for pc,(length,digest) in spans.items():
    blob=exe[pc-0x8000F800:pc-0x8000F800+length]
    require(hashlib.sha256(blob).hexdigest()==digest,f'Exact native producer/consumer {pc:08X}')
    for i in range(0,len(blob),4):code[pc+i]=u32(blob,i)
checks=0;cases=[]
for count,allowed in [(50,True),(63,True),(64,False),(127,False),(242,False)]:
    cpu=Scalar(code);cpu.map(0x80071AF4,0x200);cpu.map(0x8006FCF4,0x100);cpu.r[29]=0x80071AF4
    refused=False
    try:
        for i in range(count):
            cpu.r[25]=0x8008C000+i*116;cpu.r[17]=cpu.r[25]+0x70;cpu.r[9]=0;cpu.r[22]=0x8006FCF5+i%255
            cpu.run(0x800272D4,{0x80026B74},maximum=30)
        cpu.run(0x8002768C,{0x80027690},maximum=2)
    except AssertionError as e:
        require('Unmapped fixture write' in str(e),'Only strict owner overflow is expected');refused=True
    require(refused!=allowed,f'Close queue admitted boundary {count}');checks+=1
    require(all(a>=0x8006FCF4 and a+n<=0x8006FDF4 or a>=0x80071AF4 and a+n<=0x80071CF4 for a,n,_ in cpu.writes),'No writes outside exact native queue/cache owners');checks+=1
    cases.append(dict(queue='closeHQ',faces=count,strictOwnerOverflow=refused,instructions=cpu.instructions))
for count,allowed in [(50,True),(127,True),(128,False),(242,False)]:
    cpu=Scalar(code);cpu.map(0x800718F4,0x200);cpu.r[15]=0x800718F4;refused=False
    try:
        for i in range(count):
            cpu.r[5]=0x8008C000+i*116|3;cpu.run(0x80025BA4,{0x80025BAC},maximum=3)
        cpu.run(0x800261A4,{0x800261A8},maximum=2)
    except AssertionError as e:
        require('Unmapped fixture write' in str(e),'Only strict owner overflow is expected');refused=True
    require(refused!=allowed,f'HP queue admitted boundary {count}');checks+=1
    cases.append(dict(queue='HPsectors',sectors=count,strictOwnerOverflow=refused,instructions=cpu.instructions))
# Execute actual native LP/HP face-index consumers. The quad packet strip
# swaps the HP perimeter corners 2/3; LP stores that same strip explicitly.
for kind in ('quad','triangle'):
    hp=(0<<24|1<<16|2<<8|3) if kind=='quad' else (2<<24|1<<16)
    lp=(1<<20|3<<14|2<<8) if kind=='quad' else (1<<20|2<<14|2<<8)
    cpu=Scalar(code);cpu.map(0x80090000,32);cpu.r[17]=0x80090000;cpu.r[14]=hp
    target=cpu.run(0x80026B78,{0x80026BA4,0x80027168},maximum=20)
    expected=[0,4,8,12] if kind=='quad' else [8,4,0,0]
    require([cpu.r[i] for i in (1,2,3,4)]==expected and target==(0x80026BA4 if kind=='quad' else 0x80027168),'Exact HP corner masks and triangle discrimination');checks+=1
    cpu=Scalar(code);cpu.r[13]=lp;cpu.r[29]=0x1F800000
    target=cpu.run(0x80026398,{0x800263C0,0x800265D0},maximum=20)
    require(cpu.r[10]==8 and cpu.r[11:13]==([24,16] if kind=='quad' else [16,16]) and target==(0x800263C0 if kind=='quad' else 0x800265D0),'Exact LP corner masks and triangle discrimination');checks+=1
# Reproduce the first observed bad read after a compact HQ header replaces an
# HP sector pointer. Pipeline semantics complete ANDI then XOR before the LW.
cpu=Scalar(code);cpu.r[25]=0x20023862
try:cpu.run(0x800267F0,{0x80026800},maximum=4);raise AssertionError('Invalid header pointer accepted')
except AssertionError as e:require('Unmapped native read 20023868+4' in str(e),'Exact first observed invalid read');checks+=1
report.parent.mkdir(parents=True,exist_ok=True)
report.write_text(json.dumps(dict(sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),executableSha256=hashlib.sha256(exe).hexdigest(),checks=checks,cases=cases,nativeInstructionSpans=7,firstObservedReadReproduced='0x20023868',scalarOnly=True,runtimeVerified=False),indent=2)+'\n')
print(f'NATIVE_AUTHORED_TERRAIN_QUEUES_SCALAR_OK checks={checks} cases={len(cases)} firstBadRead=20023868')
