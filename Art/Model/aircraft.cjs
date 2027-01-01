'use strict';
const {Scene,add,sub,mul,mix}=require('./geometry.cjs');
const both=fn=>{fn(1);fn(-1);};
function head(m,x,z,r=13,coax=false){
 const stub=(level,key)=>{
    m.rod('mast','metal',[x,0,level-22],[x,0,level],r*.39,r*.32);
    m.rod('rotor-seat','frame',[x,0,level-6],[x,0,level-2],r,r*.94,36);
    m.rod('bearing','dark',[x,0,level-2],[x,0,level],r*.78,r*.78,36);
    m.point(key,x,0,level);
 };
 if(coax)stub(z-15,'rotor2');
 stub(z,'rotor');
}
function beam(m,x,y,h,r,points){
 const profile=[[x,y,h,r*.7,r*.55],...points];
 return m.loft('boom','round','x',profile);
}
function stabilizers(m,x,z,span,root,tip,sweep,dihedral=1,plates=false){
 both(k=>{
  const rows=[[5,x,z,root/2,4],[span*.66,x+sweep*.7,z+dihedral*.5,(root*.38+tip*.62)/2,3.8],
       [span-3,x+sweep,z+dihedral,tip/2,3.5],[span,x+sweep-1,z+dihedral,tip/2-2,2.4]];
  m.loft('stabilizer','deck','y',rows.map(([t,...rest])=>[k*t,...rest]).sort((a,b)=>a[0]-b[0]),.51,false);
  if(plates)m.loft('end-fence','fin','z',[[z+dihedral-3,x+sweep,span*k,tip*.48,2],
       [z+dihedral+5,x+sweep-2,span*k,tip*.52,2.5],[z+dihedral+16,x+sweep-7,span*k,tip*.3,1.5]],.68,false);
 });
}
function winch(m,x,y,z){
  m.block('hoist-bracket','band',[x,y-6,z-1],[18,14,10]);
  m.rod('hoist-drum','frame',[x-10,y,z],[x+10,y,z],5.5);
  m.rod('hoist-axle','joint',[x-12,y,z],[x-8,y,z],4);
  m.rod('hoist-line','metal',[x+8,y+2,z],[x+8,y+2,z-15],1.3);
  m.rod('hoist-latch','joint',[x+8,y+2,z-15],[x+12,y+2,z-13],1.65);
  m.point('hook',x+8,y+2,z-15);
}
function louvres(part,x,angle,k,n,width=3,arc=16,slant=-4,pitch=6){
 for(let i=0;i<n;i++)part.patch('louvre','vent',x+i*pitch,x+i*pitch+width,k*angle,k*(angle+arc),slant,slant,.42);
}
function ladder(m,x,y,z,offset){
 m.rod('strut','frame',[x,y*.62,z],[x+offset,y,4],5,4);
}
function Lantern(m){
 m.group('skids',()=>both(k=>{
     let y=47*k;
     ladder(m,207,y,39,6);ladder(m,301,y,39,7);
     m.loft('runner','metal','x',[[178,y,4,2.5,2.6],[185,y,4,4,4],[319,y,4,4,4],[335,y,6,4,4],[346,y,13,3,3]],.8);
 }));
 m.group('empennage',()=>{
    const boom=beam(m,66,0,67,11,[[86,0,66,9,10],[130,0,65,13.4,15],[182,0,62,24,24]]);
    stabilizers(m,105,65,58,21,15,-9,4,true);
    m.loft('rudder','fin','z',[[48,68,0,10,3],[63,70,0,11,5],[82,68,0,12,5],[98,53,0,12,4],[104,42,0,9,3]],.58,false);
    // A real opening, with separate fan blades inside the tail plane.
    const center=[43,0,71];
    m.ring('duct','frame',center,26,6.8,4.4);
    m.rod('fan-shaft','joint',[43,-6,71],[43,6,71],5,5,20);
    for(let i=0;i<8;i++){
        let a=i*Math.PI/4+.3;
        m.rod('impeller','graphite',[43+Math.cos(a)*4,0,71+Math.sin(a)*4],
             [43+Math.cos(a+.1)*22,0,71+Math.sin(a+.1)*22],2.7,2.2);
    }
 });
 const hull=m.loft('cabin','skin','x',[
      [119,0,64,9,10],[141,0,62,21,24],[173,0,59,33,33],[210,0,56,42,41],[264,0,56,46,43],
      [307,0,55,47,44],[340,0,54,43,40],[363,0,53,33,32],[382,0,51,20,20],[390,0,50,5,5],[391,0,50,.1,.1]
 ],.9);
 both(k=>{
   // Clear areas are cut from the same curved shell as the cabin.
   hull.patch('roof-glass','glass',287,327,k*1.7,k*53,0,4,.55,2);
   hull.patch('shield','glass',330,388,k*1.7,k*56,4,0,.62,2.1);
   hull.patch('chin','pane',354,387,k*60,k*113,10,-3,.55,2.6);
   hull.patch('door-glass','pane',297,348,k*58,k*110,9,-3,.56,6);
   hull.patch('side-hatch','frame',207,287,k*53,k*125,10,11,.4,2);
   hull.patch('window','pane',210,242,k*61,k*104,7,7,1.1,3.5);
   hull.patch('medallion','white',249,283,k*60,k*106,6,6,1.1,2.5);
   hull.patch('rescue-stripe','dark',262,270,k*66,k*100,4,4,2.2);
   hull.patch('rescue-stripe','dark',255,280,k*78,k*89,2,2,2.2);
   louvres(hull,165,56,k,3,3.9,17,-4,7.5);
 });
 m.group('turbine',()=>{
   m.loft('powerpack','round','x',[[150,0,85,6,5],[176,0,87,18,16],[205,0,90,25,19],
    [249,0,95,28,17],[270,0,94,23,11],[282,0,90,15,6]],.82);
   m.rod('exhaust','edge',[149,0,94],[192,0,91],9.5,13.5);
   m.rod('opening','graphite',[148,0,94],[150,0,93],8.3,8.4);
   head(m,245,120,15);
 });
 winch(m,288,42,80);
 // Chin trunnions sit low enough to expose the barrel below the nose.
 m.point('mount',372,0,9);
}
function tailFan(m,x,z,k=1,span=29,count=5){
  const y=k*10;
  m.rod('tail-drive','joint',[x,0,z],[x,y+3*k,z],3.7,3.8);
  const bladeRadius=span;
  for(let i=0;i<count;i++){
     let a=.34+i*Math.PI*2/count;
     const at=(d,b=0)=>[x+d*Math.cos(a)-b*Math.sin(a),y,z+d*Math.sin(a)+b*Math.cos(a)];
     m.rod('tail-blade','graphite',at(2),at(bladeRadius,1.5),1.6,2.1,10);
  }
  m.spindle('tail-hub','rim','y',[x,y+2*k,z],[3.3,4.4,4.4]);
}
function engines(m,{x1=143,x2=267,y=19,z=84,r=15,h=16,slotted=true}={}){
  both(k=>{
     const side=k*y,d=x2-x1;
     const c=m.loft('engine','round','x',[
        [x1,side,z,7,9],[x1+d*.14,side,z,r*.83,h*.84],
        [x1+d*.42,side,z+2,r,h],[x2-19,side,z,r*.97,h*.89],[x2-6,side,z-1,r*.84,h*.78],
        [x2,side,z-4,r*.61,h*.57]],.89);
     m.rod('exhaust','edge',[x1-13,side,z+1],[x1+21,side,z+1],r*.65,r*.82,26);
     m.rod('outlet','graphite',[x1-14,side,z+1],[x1-12,side,z+1],r*.54,r*.57,26);
     m.spindle('intake','joint','x',[x2-2,side,z-3],[4,r*.69,h*.67]);
     m.spindle('throat','black','x',[x2+1,side,z-2],[2,r*.46,h*.48]);
     if(slotted)louvres(c,x1+d*.32,36,k,5,2.3,38,-1,5);
  });
}
function Gannet(m){
 m.group('tail',()=>{
    const boom=beam(m,50,0,66,8,[[76,0,64,10,12],[135,0,56,13,16],[178,0,50,19,21]]);
    m.loft('fin','fin','z',[[53,65,0,16,4],[67,61,0,23,7],[88,46,0,15,5],[106,38,0,12,4],[110,36,0,9,3]],.73,false);
    stabilizers(m,86,67,54,23,17,-6,5);
    tailFan(m,45,91,-1,26,5);
 });
 const side=m.loft('boat','skin','x',[
   [126,0,56,12,16],[146,0,51,21,26],[172,0,45,36,41],[201,0,44,41,44],[277,0,44,42,44],
   [314,0,45,40,41],[346,0,46,36,35],[369,0,42,29,25],[382,0,39,19,17],[389,0,40,3,7]],.73);
 both(k=>{
   side.patch('windscreen','glass',322,359,2.6*k,58*k,4,0,.61,2.4);
   side.patch('pilots-window','pane',308,353,64*k,104*k,2,-13,.63,2.7);
   side.patch('forward-glass','glass',360,371,39*k,83*k,-11,0,.61,1.5);
   side.patch('hatch','frame',181,298,54*k,125*k,0,0,.3,1.1);
   for(let x of [190,227,265])side.patch('window','pane',x,x+26,70*k,102*k,-1,0,1.12,3);
   side.patch('rail','lip',178,297,54*k,58*k,0,0,1.3);
   side.patch('handle','joint',279,289,110*k,116*k,0,0,1.2);
   louvres(side,155,59,k,4,3.1,23,0,6);
   // Each float joins two independent load-bearing outriggers.
   for(let x of [185,272])m.rod('float-strut','frame',[x,k*32,29],[x-3,k*68,22],5.5,6.1);
   let tank=m.loft('sponson','round','x',[
      [146,k*68,15,5,7],[157,k*68,16,13,13],[182,k*68,16,16,16],
      [264,k*68,16,16,16],[289,k*68,18,14,14],[307,k*68,22,6,6],[311,k*68,24,1,1]],.77);
   for(let x of [174,263])tank.patch('float-band','band',x,x+7,-125,125,0,0,.62);
   tank.patch('step','edge',154,294,95*k,126*k,0,2,.61,2);
 });
 m.loft('deck','deck','x',[[143,0,68,16,9],[184,0,74,34,21],[239,0,75,35,23],
         [273,0,74,30,19],[307,0,70,21,10],[317,0,68,12,5]],.78);
 engines(m,{x1:163,x2:276,y:21,z:88,r:14,h:14});
 head(m,242,118,15);
 winch(m,297,40,69);
 m.point('mount',377,0,9);
}
function gear(m,x,y,pickup,z=33,r=9,faired=true){
 // Wheel axles run across the fuselage. Treads touch z=0 on every model.
 const k=Math.sign(y);
 m.rod('oleo','metal',pickup,[x,y,r],4.6,3.5);
 m.rod('tire','rubber',[x,y-4,r],[x,y+4,r],r,r,32);
 m.rod('axle','joint',[x,y+k*4,r],[x,y+k*4.85,r],r*.55,r*.57,24);
 if(faired){
    m.loft('wheel-spat','round','x',[[x-16,y,z-3,2,3],[x-10,y,z,7,6.6],
      [x+6,y,z,7.5,6.2],[x+13,y,z-2,5.5,5],[x+16,y,z-3,3,3]],.66);
 }
}
// The narrowest part of the Trestle bay is x=136..293. Leave room at
// both ends for the legs and at the front for the slope of the cab.
// One set of dimensions drives the physical shell, hard locks, cables,
// loose sprite, shadows and the rotating hangar view.
const freight={center:214,length:144,beam:90,eyeX:63,eyeY:40,canvas:[4.5,5.8]};
function container(m,z=0){
  m.group('pod',()=>{
     const {center:x,length,beam,eyeX,eyeY}=freight;
     const side=beam/2;
     m.block('box','joint',[x,0,z+29],[length-3,beam,56],4);
     m.block('lid','edge',[x,0,z+55],[length-1,beam+1,5],2);
     for(let i=0;i<10;i++){
        const a=x-54+i*12;
        m.block('top-rib','frame',[a,0,z+58],[5.5,beam-6,4],1);
        both(k=>m.block('side-rib','frame',[a,k*side,z+29],[5.5,5,50],1));
     }
     both(k=>{
        m.block('upper-rim','metal',[x,k*side,z+53],[length,5,5]);
        m.block('lower-rim','metal',[x,k*side,z+4],[length,5,6]);
        for(let i of [x-eyeX,x+eyeX]){
           m.block('corner-piece','edge',[i,k*(side+1),z+30],[9,6,56]);
           m.block('catch','graphite',[i,k*(side+3),z+26],[11,5,10]);
           m.block('eye-plate','metal',[i,k*eyeY,z+57],[14,14,4],2);
           m.rod('eye','dark',[i,eyeY*k,z+56],[i,eyeY*k,z+62],3.4,3.4);
        }
        m.block('panel','graphite',[x,k*(side+2),z+26],[28,4,27]);
        m.block('elevator','white',[x,k*(side+4),z+25],[5,3,14]);
        for(let j of [-1,1])m.rod('arrow','white',[x,k*(side+5),z+34],[x+7*j,k*(side+5),z+27],2.1);
        // Twin doors with inset hinges and two locking bars on the ends.
        const end=x+k*(length/2-1);
        m.block('end-seam','graphite',[end,0,z+29],[2,3,49]);
        both(j=>{
           m.rod('latch-bar','metal',[end,21*j,z+6],[end,21*j,z+51],1.7);
           m.block('latch','graphite',[end,17*j,z+25],[4,12,5]);
        });
     });
  });
}
function Trestle(m){
 m.f={...m.f,deck:86};
 m.group('empennage',()=>{
     beam(m,46,0,85,7,[[60,0,84,8,11],[103,0,81,12,16],[149,0,83,17,18]]);
     m.loft('fin','fin','z',[[71,60,0,18,4],[91,48,0,15,5],[120,35,0,13,4],[128,32,0,9,3]],.71,false);
     tailFan(m,40,104,1,25,5);
 });
 both(k=>{for(let x of [126,303]){
     m.group('support',()=>{
         const side=x<200?-1:1;
         let tip=x+side*14;
         let sections=[[7,x,85,11,11],[23,x,80,10,10],[47,x+side*4,59,8,8],
           [70,tip,31,6,6],[76,tip,20,6,5]];
         m.loft('leg','frame','y',sections.map(([y,...rest])=>[k*y,...rest]).sort((a,b)=>a[0]-b[0]),.41,false);
         m.rod('brace','band',[x+side*12,12*k,82],[tip+side*3,67*k,31],3.7,2.6);
         gear(m,tip,k*75,[tip,k*68,35],22,11,true);
     });
 }});
 m.group('truss',()=>{
     m.loft('main-spar','skin','x',[[98,0,82,10,11],[120,0,84,19,17],[156,0,87,20,17],
          [272,0,87,20,17],[306,0,85,18,18],[334,0,86,21,17]],.37,false);
     both(k=>{
        m.block('recess','vent',[214,k*20,85],[160,2.5,23],.5);
        for(let i=0;i<6;i++)for(let j of [0,1]){
           let z1=j?95:75,z2=j?75:95;
           m.rod('truss-brace','frame',[136+(i*2+j)*13,k*22,z1],[149+(i*2+j)*13,k*22,z2],2.15);
        }
        m.block('chord','frame',[215,k*21,74],[168,5,5]);
        for(let x of [freight.center-freight.eyeX,freight.center+freight.eyeX]){
           m.rod('outrigger','frame',[x,k*17,77],[x,k*freight.eyeY,73],4);
           m.rod('cable','graphite',[x,k*19,88],[x,k*freight.eyeY,73],2.6);
           m.block('lock','joint',[x,k*freight.eyeY,69],[12,9,10]);
        }
     });
     m.block('upper-deck','edge',[213,0,104],[166,16,4]);
     engines(m,{x1:174,x2:256,y:24,z:101,r:13,h:14});
     head(m,216,131,12);
 });
 m.group('flight-deck',()=>{
    let nose=m.loft('capsule','skin','x',[[290,0,80,13,19],[303,0,69,27,34],[326,0,63,34,43],
        [359,0,63,34,43],[382,0,64,26,34],[390,0,65,12,18],[392,0,64,4,9]],.62);
    both(k=>{
        nose.patch('shield','glass',349,379,k*2,k*61,-7,4,.63,2);
        nose.patch('brow','glass',382,391,k*2,k*55,3,-.25,.84,1);
        nose.patch('window','pane',318,340,k*62,k*105,1,6,.58,2);
        nose.patch('canopy','glass',345,382,k*67,k*109,6,-3,.64,2);
        nose.patch('lower-glass','pane',354,382,k*115,k*137,7,-4,.64);
        nose.patch('step','edge',314,347,k*116,k*121,0,0,.4);
        louvres(nose,312,17,k,4,2.8,21,0,5);
    });
 });
 m.point('hook',freight.center,0,66);m.point('podCenter',freight.center,0,34);m.point('mount',380,0,10);
}
function wings(m,k,attack){
 const a=attack?110:106;
 const panels=attack?[[21,219,47,45,9],[57,211,45,39,7],[97,183,42,27,5],[120,170,42,21,3]]:
               [[20,218,58,39,8],[60,208,50,31,6],[91,191,46,26,4],[119,180,41,20,3]];
 m.loft('stub-wing','deck','y',panels.map(([y,...p])=>[k*y,...p]).sort((a,b)=>a[0]-b[0]),.62,false);
 let outer=attack?166:177,b=attack?190:197;
 // The rail and the inner sponson are part of the assembly. The fitted
 // weapon is rendered separately at the model's hardpoint.
 m.rod('rail','edge',[outer-31,k*118,42],[outer+41,k*118,42],5.8,5.8,16);
 m.spindle('end-cap','joint','x',[outer+41,k*118,42],[4,5.5,5.5]);
 m.rod('pylon','band',[b,83*k,48],[b,83*k,25],7.2);
 const pod=m.loft('sponson','round','x',[[b-47,83*k,29,4,5],[b-40,83*k,29,11,11],[b+29,83*k,29,12,12],
   [b+41,83*k,29,10.8,11],[b+48,83*k,29,4,4]],.87);
 for(let x of [b-30,b+26])pod.patch('strap','band',x,x+5,-124,124,0,0,.55);
 m.spindle('sensor','dark','x',[b+46,83*k,29],[3,6,6]);
 // The receiver sits at the front of the sponson. The pod can only
 // eject forward. Shrike uses this rail instead of its chin for rockets.
 if(attack)m.point(k<0?'mount':'mount2',b+58,83*k,19);
 else if(k>0)m.point('podRail',b+58,83,19);
}
function Shrike(m){
 m.group('tail',()=>{
    let spar=beam(m,38,0,72,8,[[58,0,73,9,10],[98,0,67,13,16],[144,0,55,18,24],[175,0,48,25,26]]);
    spar.patch('sleeve','band',91,101,-141,141,-4,-4,.56);
    stabilizers(m,86,74,55,25,17,-12,1,true);
    m.loft('tailfin','fin','z',[[56,55,0,16,5],[75,47,0,22,6],[95,38,0,15,4],[111,30,0,12,3]],.71,false);
    tailFan(m,40,90,1,29,4);
 });
 both(k=>{gear(m,153,k*24,[153,k*21,35],18,8,false);wings(m,k,false);});
 both(k=>gear(m,326,k*16,[321,k*8,28],16,8,false));
 m.group('armor',()=>{
    let body=m.loft('hull','skin','x',[
      [119,0,57,14,18],[140,0,52,29,30],[165,0,48,41,38],[221,0,47,45,39],
      [255,0,46,43,38],[279,0,43,32,34],[306,0,40,25,30],[334,0,37,23,26],
      [367,0,37,21,22],[382,0,35,13,15],[388,0,35,4,7]],.73);
    both(k=>{
      body.patch('hatch','frame',149,249,51*k,123*k,0,4,.28);
      for(let x of [155,179,203,227])body.patch('port','pane',x,x+16,69*k,98*k,-1,1,1,2.4);
      body.patch('rail','edge',145,251,k*54,k*59,0,2,1.1);
      louvres(body,133,66,k,3,2.5,20,3,5);
    });
 });
 const upper=m.loft('pilot','deck','x',[[240,0,62,20,13],[262,0,67,28,21],[280,0,69,30,26],
    [295,0,69,29,25],[312,0,64,23,20],[321,0,57,12,11],[323,0,55,6,5]],1);
 const lower=m.loft('gunner','round','x',[[302,0,46,18,12],[320,0,50,23,23],[339,0,51,26,28],
    [353,0,50,26,27],[372,0,47,21,23],[384,0,44,13,13],[388,0,41,6,5]],.94);
 both(k=>{
    upper.patch('upper-pane','glass',264,288,k*2,k*64,1,3,.6,3);
    upper.patch('brow','glass',291,314,2*k,68*k,3,-2,.6,2);
    upper.patch('side','pane',264,309,73*k,106*k,3,-8,.75,2);
    lower.patch('bubble','glass',320,349,3*k,64*k,-2,2,.56,3);
    lower.patch('glass','glass',352,381,3*k,65*k,3,1,.62,2);
    lower.patch('side','pane',319,356,71*k,111*k,5,0,.67,2.5);
    lower.patch('corner','pane',359,380,72*k,104*k,1,-7,.6,2);
 });
 m.block('bumper','edge',[360,0,20],[34,21,10],4);
 m.spindle('sensor','graphite','x',[380,0,29],[11,10,9]);
 m.rod('laser','rim',[388,0,29],[391,0,29],5,4);
 m.loft('transmission','deck','x',[[130,0,69,15,13],[191,0,82,30,22],[240,0,82,23,23],[265,0,80,10,10]],.92);
 engines(m,{x1:149,x2:256,y:24,z:89,r:16,h:17});
 // Retracted troop winch on the right-hand door rail, ahead of the stub wing.
 winch(m,243,48,77);
 head(m,216,124,15);
 m.point('mount',380,0,2);
}
function Kestrel(m){
 m.group('box-tail',()=>{
    both(k=>{
      m.loft('spar','round','x',[[35,k*47,60,7,10],[69,k*44,59,9,10],
          [137,k*35,57,12,14],[175,k*30,54,17,17]],.78);
      m.loft('fin','fin','z',[[49,56,k*46,21,4.5],[63,47,k*48,20,5],
         [91,30,k*55,16,4],[101,25,k*58,11,3]],.65,false);
    });
    m.loft('stabilator','deck','y',[[-52,47,57,14,3],[-37,45,56,15,4],[0,56,57,15,4.5],
           [37,45,56,15,4],[52,47,57,14,3]],.67,false);
 });
 both(k=>{gear(m,157,k*21,[160,k*20,36],18,9,false);wings(m,k,true);});
 both(k=>gear(m,316,k*17,[319,k*10,36],17,9,false));
 const hull=m.loft('armor','skin','x',[[115,0,48,14,14],[137,0,49,26,27],[191,0,50,35,38],[231,0,49,34,41],
    [252,0,49,31,42],[277,0,46,27,39],[301,0,45,24,33],[321,0,39,23,29],
    [352,0,36,22,24],[376,0,34,19,17],[388,0,30,8,9]],.63);
 const glass=m.loft('tandem','deck','x',[[240,0,68,16,14],[260,0,70,23,23],[290,0,66,22,23],[313,0,58,21,15],
       [322,0,58,21,15],[341,0,55,21,16],[352,0,53,21,15],[375,0,43,17,10],[380,0,41,14,8]],.54,false);
 both(k=>{
    glass.patch('aft','pane',258,285,k*4,k*57,-3,3,.67,1);
    glass.patch('aft-wind','glass',289,311,k*4,k*57,3,1,.68,1);
    glass.patch('hatch','glass',256,304,67*k,111*k,4,6,.76,1);
    glass.patch('fore','pane',318,345,k*4,k*58,2,2,.68,1.4);
    glass.patch('fore-wind','glass',349,373,k*4,k*59,1,4,.69);
    glass.patch('observer','glass',317,360,k*70,k*112,7,7,.81,1);
    hull.patch('plate','frame',248,364,k*86,k*116,13,11,.8,1);
    hull.patch('inlet','vent',266,282,k*92,k*102,3,3,1.6);
    let turbine=m.loft('powerpack','round','x',[[126,k*37,62,8,10],[146,k*39,68,16,16],[171,k*39,70,17,17],
       [217,k*36,69,17,18],[246,k*31,65,11,13]],.58,false);
    turbine.patch('inlet','glass',133,167,k*30,k*86,2,-13,.6);
    louvres(turbine,173,27,k,6,2.9,45,-4,6);
    m.block('exhaust','graphite',[129,k*37,64],[11,16,13],3);
    m.spindle('scoop','edge','x',[233,k*32,71],[15,11,12]);
 });
 m.loft('cowling','deck','x',[[136,0,65,12,15],[190,0,85,24,18],[226,0,84,21,19],[250,0,79,15,12]],.77);
 m.block('sight','graphite',[381,0,34],[20,27,13]);
 m.block('rangefinder','rim',[391,0,34],[4,11,7]);
 head(m,218,135,13,true);
}
const designs={Lantern,Gannet,Trestle,Shrike,Kestrel};
function build(f){
 let m=new Scene(f);
 designs[f.name](m);
 // Centers on the lateral hatch plane, in the same model coordinates as
 // the glass, undercarriage and mast. +Y is the aircraft's right-hand side.
 const [x,y,z]={
   Lantern:[247,44,55],Gannet:[238,42,45],Trestle:[328,34,65],
   Shrike:[199,45,48],Kestrel:[282,26,60]
 }[f.name];
 m.point('doorRight',x,y,z);
 m.point('doorLeft',x,-y,z);
 return m;
}
module.exports={build,container,freight};
