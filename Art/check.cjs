/* Offline art validation. Run after rebuilding or editing the textures. */
'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {PNG}=require('pngjs');
const fleet=require('../Fleet.json'),geo=require('./Geometry.json');
const root=path.join(__dirname,'..','Mod','Textures','LowSkies');
const paths=dir=>fs.readdirSync(path.join(root,dir)).filter(x=>x.endsWith('.png')).map(x=>dir+'/'+x.slice(0,-4));
function image(id) {
 const file=path.join(root,id+'.png');
 const {width:w,height:h,data}=PNG.sync.read(fs.readFileSync(file),{checkCRC:true});
 let left=w,right=-1,top=h,bottom=-1,visible=0,painted=0,hue=0,other=0;
 for(let i=0;i<data.length;i+=4) {
   if(data[i+3]<30)continue;
   const x=(i/4)%w,y=i/4/w|0,r=data[i],g=data[i+1],b=data[i+2];
   visible++;
   if(r>128)painted++;
   hue=Math.max(hue,Math.abs(r-g),Math.abs(r-b));
   other=Math.max(other,g,b);
   left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=Math.max(bottom,y);
 }
 assert(visible>0,id+' is empty');
 return {id,w,h,hue,other,visible,painted,pad:Math.min(left,top,w-1-right,h-1-bottom),extent:right-left+1};
}
assert.equal(fleet.length,5);
const views=['north','east','south','west'];
assert.equal(paths('Wrecks').length,20);
for(const id of ['Gouge','Scrape']){
 const mark=image('Effects/'+id);assert(mark.pad>0 && mark.visible>5000 && mark.h>2*mark.w,id);
}
for(const f of fleet)for(const view of views){
 const wreck=image('Wrecks/'+f.name+'_'+view);
 const original=image('Hulls/'+f.name+'/'+f.name+'_'+view);
 assert(wreck.w===original.w && wreck.h===original.h && wreck.pad>0 && wreck.visible>original.visible*.42,'Check '+wreck.id);
}
const guns={Swivel:[1.12,241.75],Belt:[1.32,246.75],Hammer:[1.32,248],Lance:[1.32,250.5],Salvo:[1.44,243]};
const readPart=id=>PNG.sync.read(fs.readFileSync(path.join(root,id+'.png')));
const gunArt=Object.fromEntries([...Object.keys(guns),'Socket'].map(n=>[n,readPart('Equipment/'+n)]));
for(const [id,[scale,lip]] of Object.entries(guns)){
 const {data,width:w,height:h}=gunArt[id];
 assert(w===256 && h===256,id+' needs a 256 px canvas');
 let x=w-1;while(x>0 && data[4*(128*w+x)+3]===0)x--;
 assert(Math.abs(x+data[4*(128*w+x)+3]/255-lip)<.01,id+' update muzzle length in Muzzles.cs');
}
// A fitting must overlap its aircraft and leave its muzzle outside the
// outline. Check the real art and mounts with the hardware under the hull.
function checkFittings(f,model,v,id){
 const {data:d,width:w,height:h}=readPart(id);
 const side=v==='east'||v==='west',[W,H]=side?[...model.draw].reverse():model.draw;
 const yaw=views.indexOf(v)*Math.PI/2,dx=Math.sin(yaw),dz=Math.cos(yaw);
 const occupied=(x,z)=>{
   let a=Math.floor((.5+x/W)*w),b=Math.floor((.5-z/H)*h);
   return a>=0 && a<w && b>=0 && b<h && d[4*(b*w+a)+3]>127;
 };
 for(let i=0;i<f.mounts;i++)for(const [name,[scale,lip]] of Object.entries(guns)){
   if((name==='Lance'||name==='Salvo') && f.massLimit<30 || name==='Hammer' && f.massLimit<12)continue;
   const pos=model.views[v];
   const [x,z]=i?pos.mount2:(name==='Salvo' && pos.podRail)||pos.mount;
   const length=(lip/256-.5)*scale,desc=id+' '+i+' '+name;
   assert(!occupied(x+dx*length,z+dz*length),desc+' muzzle buried');
   let contact=0;
   for(let j=0;j<256;j+=4)for(let k=0;k<256;k+=4){
     if(gunArt.Socket.data[4*(j*256+k)+3]<127)continue;
     const a=(k-128)*1.48/256,b=(j-128)*1.48/256;
     if(occupied(x+dx*a+dz*b,z+dz*a-dx*b))contact++;
   }
   assert(contact>12,desc+' mounting shoe lost contact');
 }
}
for(const f of fleet) {
 const model=geo[f.name];
 const rotor=image('Rotors/'+f.name+'Rotor');
 assert(rotor.w===rotor.h && rotor.hue===0 && rotor.pad>0,'Check '+rotor.id);
 let length;
 for(const v of views){
   const id='Hulls/'+f.name+'/'+f.name+'_'+v;
   checkFittings(f,model,v,id);
   const hull=image(id),mask=image(id+'m');
   assert.equal(hull.hue,0,'Color baked into '+id);
   assert(hull.pad>=1,'Clipped '+id);
   assert.equal(hull.w,mask.w,id+' mask width');
   assert.equal(hull.h,mask.h,id+' mask height');
   assert.equal(mask.other,0,id+' mask has green or blue channels');
   assert.equal(mask.visible,mask.w*mask.h,id+' mask must have an opaque black backing');
   assert(mask.painted>hull.visible*.24 && mask.painted<hull.visible*.98,id+' paint coverage');
   if(v==='east' || v==='west'){
     const span=hull.extent/hull.w*model.draw[1];
     assert(Math.abs(span-f.visible)<.09,id+' expected '+f.visible+' cells, saw '+span.toFixed(2));
     if(v==='east')length=span;
   }
   for(const name of ['rotor','mount','doorRight','doorLeft',...(f.mounts===2?['mount2','rotor2']:[]),...(f.name==='Shrike'?['podRail']:[]),...(f.winch?['hook']:[])]){
      const xy=model.views[v][name];
      assert(xy?.length===2 && xy.every(Number.isFinite),id+' missing '+name);
   }
 }
 console.log(f.name+' • '+length.toFixed(2)+' cells across, four views and masks');
}
for(const [dir,count] of [['UI',20],['Icons',5],['Refits',6]]){
 const entries=paths(dir);
 assert.equal(entries.length,count,'Unexpected number of '+dir+' icons');
 for(const id of entries){
   const icon=image(id);
   assert(icon.w===128 && icon.h===128 && icon.pad>=2 && icon.visible>1500,'Check '+id);
 }
}
// These two actions share the rescue harness. At 50 px the clear strip
// between the spreader and the pawn's head still needs to read as air.
for(const id of ['Hoist','Lower']){
 const file=path.join(root,'UI',id+'.png');
 const {width:w,data:d}=PNG.sync.read(fs.readFileSync(file));
 const alpha=(x,y)=>d[4*(y*w+x)+3];
 for(let y=33;y<40;y++)for(let x=23;x<51;x++)assert(alpha(x,y)<10,id+' cable touches head');
 for(let y=34;y<71;y++){
   assert(alpha(12,y)>200 && alpha(62,y)>200,id+' missing side leads');
 }
 assert(alpha(37,95)>240 && alpha(23,95)>240 && alpha(49,95)>240,id+' missing hip belt');
}
const casts=paths('Shadows');
assert.equal(casts.length,17,'Wrong number of projection masks');
for(const f of fleet){
 const ids=[f.name+'Low',f.name+'High',f.name+'Blades'];
 if(f.name==='Trestle')ids.push('TrestleLoadedLow','TrestleLoadedHigh');
 for(const id of ids){
  const a=image('Shadows/'+id);
  assert(a.hue===0 && a.other===0 && a.visible>500 && a.pad>3,'Check '+id);
  const extent=id.endsWith('Blades')?[f.rotor,f.rotor]:geo[f.name].draw;
  assert(Math.abs(a.w/40-extent[0]-2.2)<.101 && Math.abs(a.h/40-extent[1]-2.2)<.101,id+' projected extent');
 }
}
for(const name of ['Puff','Foam','Debris']){
 const a=image('Effects/'+name);
 assert(a.hue===0 && a.pad>0 && a.w===a.h && a.visible<a.w*a.h/2,'Check '+a.id);
}
// Check the actual meshes at the hard stops, including protruding
// latches. Every eye must meet exactly one lock under the truss.
{
 const {build,container,freight}=require('./Model/aircraft.cjs');
 const {Scene}=require('./Model/geometry.cjs');
 const hull=build(fleet.find(f=>f.name==='Trestle')),box=new Scene(hull.f);
 container(box,4);
 const bounds=(nodes,axis)=>{
   const coords=nodes.flatMap(node=>node.vertices.map(v=>v[axis]));
   return coords.reduce(([lo,hi],x)=>[Math.min(lo,x),Math.max(hi,x)],[Infinity,-Infinity]);
 };
 const center=(node,axis)=>bounds([node],axis).reduce((a,b)=>a+b)/2;
 const legs=hull.nodes.filter(n=>n.name==='support-leg');
 const rear=bounds(legs.filter(n=>center(n,0)<freight.center),0)[1];
 const front=bounds(legs.filter(n=>center(n,0)>freight.center),0)[0];
 const [tail,nose]=bounds(box.nodes,0);
 const cab=bounds(hull.nodes.filter(n=>n.name==='flight-deck-capsule'),0)[0];
 assert(tail>rear && nose<front && nose<cab,'A corner of the pod intersects the aircraft');
 assert(freight.length/(front-rear)>.90,'Pod no longer fills the bay');
 const eyes=box.nodes.filter(n=>n.name==='pod-eye'),locks=hull.nodes.filter(n=>n.name==='truss-lock');
 assert(eyes.length===4 && locks.length===4);
 for(const [x,y] of [[-1,-1],[-1,1],[1,-1],[1,1]]){
   const located=n=>Math.abs(center(n,0)-freight.center-x*freight.eyeX)<.001 &&
      Math.abs(center(n,1)-y*freight.eyeY)<.001;
   assert(eyes.filter(located).length===1 && locks.filter(located).length===1,'An eye and its lock are not aligned');
   const stop=bounds(locks.filter(located),2),top=bounds(eyes.filter(located),2)[1];
   assert(top>=stop[0] && top<=stop[1] && Math.abs(top-hull.points.hook[2])<.001,'Missing vertical engagement');
 }
 for(const [i,axis] of [1,0].entries()){
   const [lo,hi]=bounds(box.nodes,axis);
   assert(Math.abs(hi-lo-geo.Trestle.freight.span[i])<.001,'Wrong sling clearance');
 }
 const damaged=require('./impact-pod.cjs').damaged(hull.f,4);
 const anchors=m=>m.nodes.filter(n=>n.name==='pod-eye').map(n=>n.vertices);
 assert.deepEqual(anchors(damaged),anchors(box),'The dents have displaced a lifting eye');
 for(const i of [0,1])assert.deepEqual(bounds(damaged.nodes,i),bounds(box.nodes,i),'Damaged pod no longer clears the hooks');
 const {render}=require('./Model/project.cjs');
 const combined=new Scene(hull.f);
 combined.nodes=[...hull.nodes,...box.nodes];
 for(const angle of [0,30,90,180,270]){
   const proof=render(combined,angle,'FreightProof',1.2,{span:540,tint:[230,130,36]});
   const parts=proof.hull.match(/<path id="lsFreightProof-pod-[^>]+>/g)||[];
   assert(parts.length>0 && !parts.some(p=>p.includes('-paint)')),'Vehicle color leaked onto the pod');
   assert(!proof.mask.includes('lsFreightProof-pod-') && proof.hull.includes('-paint)'),'Check freight paint mask');
 }
 console.log('Trestle load clears the legs and cab. All four eyes seat in their locks. The pod stays neutral.');
}
// The last millimetres of a lift switch from a free-standing pod to the
// regular VF cargo layer. Compare the projected silhouettes in cell units.
for(const prefix of ["","Damaged"])for(const v of views){
 const crane=geo.Trestle,across=v==='east'||v==='west';
 const [locked,loose]=['Sling','Pod'].map(n=>readPart('Cargo/'+prefix+n+'_'+v));
 const [x,z]=crane.views[v].podCenter;
 const [w,h]=across?crane.draw.slice().reverse():crane.draw;
 const [bw,bh]=across?crane.freight.canvas.slice().reverse():crane.freight.canvas;
 const opaque=(img,i,j)=>img.data[(Math.floor(j)*img.width+Math.floor(i))*4+3]>127;
 let count=0,same=0;
 for(let j=0;j<loose.height;j++)for(let i=0;i<loose.width;i++){
    const u=(x+((i+.5)/loose.width-.5)*bw)/w+.5;
    const t=(-z+((j+.5)/loose.height-.5)*bh)/h+.5;
    const a=opaque(locked,u*locked.width,t*locked.height),b=opaque(loose,i,j);
    if(a||b)count++;
    if(a&&b)same++;
 }
 assert(same/count>.99,prefix+' pod changes size or position at the '+v+' locks');
 const hook=crane.views[v].hook;
 assert(Math.abs(hook[0]-x)<.00025 && Math.abs(hook[1]-z-32*.62*crane.craneUnit)<.0005,'Incorrect crane elevation');
}
for(const id of ['Winch','SlingSeat','Harness','Spreader','Litter','LitterBelts','Roller','Block','Shadow']){
 const part=image('Rig/'+id);
 assert(part.pad>0 && part.visible>500,'Check '+part.id);
}
// Every vertical crop needs a continuous core, two ink edges and clear
// gutters. The four strips share one texture and never share color.
const strips=readPart('Rig/Lines');
assert.equal(strips.width,256);assert.equal(strips.height,2048);
for(let y=0;y<strips.height;y++)for(let x=0;x<256;x+=64){
 const at=(u,c=3)=>strips.data[4*(y*256+x+u)+c];
 assert(at(1)===0 && at(62)===0 && at(32)===255 && at(32,0)>40);
 for(const edge of [12,51])assert(at(edge)===255 && at(edge,0)<12);
}
const belts=readPart('Rig/LitterBelts');
const fabric=(x,y)=>Array.from(belts.data.subarray(4*(y*belts.width+x),4*(y*belts.width+x)+4));
assert.deepEqual(fabric(76,96),[36,117,140,255],'medical cross');
for(const x of [38,378])for(const y of [30,174])assert(fabric(x,y)[0]>140,'missing litter attachment');
for(const x of [124,212])assert(fabric(x,70)[0]>135 && fabric(x,70)[3]===255,'dark or missing restraint');
const harness=readPart('Rig/Harness');
for(let y=0;y<120;y++)for(let x=38;x<162;x++)assert(harness.data[4*(y*harness.width+x)+3]===0,'harness crosses the face');
for(const kind of ['Single','Double'])for(const name of ['Bay','Sill','Slide']){
 const part=image('Cabin/'+kind+name);assert(part.hue===0 && part.pad>0,'Check '+part.id);
}
assert(image('Equipment/Flash').pad>0,'Check muzzle flash edge');
assert(image('Equipment/Exhaust').extent>140,'Check rocket motor plume');
assert(image('Cabin/RescueBay').hue===0,'Rescue doorway should stay neutral');
console.log('Verified 20 hulls, 20 wrecks, 20 Vehicle Framework masks, 5 rotors, 16 cargo views, 10 winch textures, 31 icons, 7 cabin layers, 17 shadow masks and 3 downwash textures plus 2 skid marks.');
