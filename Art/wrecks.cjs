/* Broken airframes use the same camera as the original five hulls. All
   changes are made in aircraft coordinates before the visibility pass. */
'use strict';
const {fleet,writeSVG}=require('./draw.cjs');
const {build}=require('./Model/aircraft.cjs');
const {fitCamera,render,views}=require('./Model/project.cjs');
const {add}=require('./Model/geometry.cjs');
const damage={
  Lantern:[-1,151,23,21], Gannet:[1,132,27,17], Trestle:[-1,171,20,19],
  Shrike:[1,135,25,24], Kestrel:[-1,155,28,21]
};
const rad=Math.PI/180;
function wreck(f){
  const scene=build(f),[side,knee,breakAngle,roll]=damage[f.name];
  function crush([x,y,z]){
    // Crumple the nose. Lay the cockpit over on one side, then fold the
    // tail at the transition between the cabin and its boom.
    const tip=Math.max(0,x-322);
    const buckled=tip*(.22+.12*Math.sin(y*.19+z*.06));
    const a=roll*side*rad,b=breakAngle*side*rad;
    let dx=x-buckled,dy=y*Math.cos(a)-(z-44)*Math.sin(a),dz=40+(z-44)*Math.cos(a)+y*Math.sin(a);
    if(x<knee){
       const rear=knee-x;
       dx=knee-rear*Math.cos(b)+dy*Math.sin(b)+Math.min(14,rear*.51);
       dy=dy*Math.cos(b)+rear*Math.sin(b);
       dz-=Math.min(39,rear*.44);
    }
    const root=Math.max(0,Math.min(1,(z-77)*.029));
    dx-=root*12;
    dy+=root*side*8;
    const floor=dz-11-Math.max(0,x-286)*.19;
    return [dx,dy,Math.max(1,floor)*.90];
  }
  for(const node of scene.nodes){
    node.vertices=node.vertices.map(crush);
    if(/(tail-blade|impeller|tire)/.test(node.name))node.material='black';
    else if(/(powerpack|engine|transmission|louvre|upper-deck|rudder)/.test(node.name))node.material='graphite';
    else if(/(hatch|sleeve|strap|fin|deck|tandem-aft)/.test(node.name))node.material='metal';
  }
  const hub=crush(scene.points.rotor);
  // One folded root, one sheared blade and a longer section on the far
  // side. The kinks and spar ends stay legible in a zoomed-out colony.
  scene.rod('hub','black',add(hub,[0,0,-8]),add(hub,[0,0,6]),12,9);
  for(let i=0;i<f.blades;i++){
    const a=(171+side*7+i*360/f.blades)*rad;
    const length=[101,48,61,24,64,28][i];
    const d=[Math.cos(a),Math.sin(a),0];
    const point=(r,w,h)=>[hub[0]+r*d[0]-w*d[1],hub[1]+r*d[1]+w*d[0],hub[2]+h];
    scene.rod('spar','joint',point(0,0,0),point(24,0,-3),6,4);
    scene.grid('fractured-blade','black',(t,s)=>{
      const r=17+t*(length-17)+t*t*(s<.5?-6:4);
      return point(r,(s-.5)*12+Math.max(0,r-43)*.49,-r*.10-Math.max(0,r-45)*.55);
    },8,4,0,'x');
    if(length>50)scene.rod('exposed-spar','rim',point(length-8,(length-43)*.49,-length*.10-Math.max(0,length-45)*.55),
       point(length+8,(length-43)*.52,-length*.12-Math.max(0,length-45)*.58),2.6,1.4);
  }
  // Torn plates, exposed ribs and two fragments alongside the fuselage.
  for(const [x,y,w] of [[308,56,31],[297,67,13],[148,-60,29],[159,-69,11],[220,66,21],[128,54,13]]){
    const p=[x,y*side,3];
    scene.block('torn-panel','graphite',p,[w,8,4]);
    scene.rod('bent-tube','metal',p,add(p,[w*.36,-side*9,2]),2);
  }
  return scene;
}
for(const f of fleet){
  const scene=wreck(f),fit={...fitCamera(scene),tint:[151,146,137]};
  for(const view of views){
    const key=f.name+'_'+view;
    const svg=render(scene,view,key,4,fit).hull;
    writeSVG('Wrecks',key,svg);
  }
}
