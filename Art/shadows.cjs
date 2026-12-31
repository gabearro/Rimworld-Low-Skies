/* Top-down casts of the five airframes. There is a compact, sharper
   contact shadow and a softer one for flight. Both share the same origin
   and padding so that a lift cannot move an outline sideways. */
'use strict';
const {fleet,writeSVG,rotorClock,bladePath}=require('./draw.cjs');
const {fitCamera,planOutline}=require('./Model/project.cjs');
const {Scene}=require('./Model/geometry.cjs');
const {build,container}=require('./Model/aircraft.cjs');
const geometry=require('./Geometry.json');
const pad=1.1; // cells on each edge, shared with Shadow.cs
function write(name,w,h,unit,body,blur){
 const inset=pad/unit,W=w+2*inset,H=h+2*inset;
 const pixels=v=>Math.ceil(v*unit*40/4)*4;
 const region='x="'+(-inset)+'" y="'+(-inset)+'" width="'+W+'" height="'+H+'"';
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+pixels(W)+'" height="'+pixels(H)+'" viewBox="'+[-inset,-inset,W,H].join(' ')+'" preserveAspectRatio="none">'+
  '<defs><filter id="soft" filterUnits="userSpaceOnUse" '+region+'><feGaussianBlur stdDeviation="'+blur/unit+'"/></filter></defs>'+
  '<g fill="#000000" filter="url(#soft)">'+body+'</g></svg>\n';
 writeSVG('Shadows',name,svg);
}
function cast(scene,name,u,scale){
 const {w,h,path}=planOutline(scene,scale);
 const outline='<path fill-rule="evenodd" d="'+path+'"/>';
 write(name+'Low',w,h,u,outline,.058);
 write(name+'High',w,h,u,outline,.23);
}
for(const f of fleet){
 const scene=build(f),fit=fitCamera(scene),unit=geometry[f.name].unit;
 cast(scene,f.name,unit,fit.scale);
 if(f.name==='Trestle'){
  const pod=new Scene(scene.f);
  container(pod,4);scene.nodes.push(...pod.nodes);
  cast(scene,f.name+'Loaded',unit,fit.scale);
 }
 let rotor='<circle cx="200" cy="200" r="23"/>';
 for(let i=0;i<f.blades;i++){
   const angle=i*360/f.blades+rotorClock[f.name];
   rotor+='<path d="'+bladePath+'" transform="rotate('+angle+' 200 200)"/>';
 }
 write(f.name+'Blades',400,400,f.rotor/400,rotor,.105);
}
