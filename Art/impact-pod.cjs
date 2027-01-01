/* A crushed but recoverable cargo shell. Work in crane coordinates, then
   project the exact same steelwork for a loose or attached container. */
'use strict';
const {writeSVG,fleet}=require('./draw.cjs');
const {Scene,add,mul}=require('./Model/geometry.cjs');
const {container,freight,build}=require('./Model/aircraft.cjs');
const {views,render,fitCamera}=require('./Model/project.cjs');
const geo=require('./Geometry.json').Trestle;
const centre=freight.center;
function refine(node){
  const vertices=node.vertices,faces=[];
  const dist=(i,j)=>vertices[i].reduce((r,x,k)=>r+(x-vertices[j][k])**2,0);
  function triangle(i,j,k){
     const x=dist(i,j),y=dist(j,k),z=dist(k,i);
     if(Math.max(x,y,z)<=36){faces.push(i,j,k);return;}
     if(y>x && y>=z)[i,j,k]=[j,k,i];
     else if(z>x && z>=y)[i,j,k]=[k,i,j];
     const mid=vertices.length;
     vertices.push(mul(add(vertices[i],vertices[j]),.5));
     triangle(i,mid,k);triangle(mid,j,k);
  }
  for(let i=0;i<node.faces.length;i+=3)triangle(...node.faces.slice(i,i+3));
  node.faces=faces;
}
function crush([x,y,z]){
  const u=x-centre;
  const peak=(p,r)=>Math.max(0,1-Math.abs(p)/r);
  const slit=u-23-y*.38;
  const fold=peak(slit,36)*peak(y-7,50);
  const edge=peak(u-37,34)*peak(y-46,43);
  const buckle=peak(u+39,29)*peak(y+32,50);
  const tip=peak(u-70,19)*peak(y-28,32)*peak(z-9,43);
  const ridge=peak(Math.abs(slit)-18,7)*peak(y-7,45);
  return [x+fold*(u>21?-4:4)-tip*12+buckle*2.7,
          y-edge*14*peak(z-31,31)+buckle*6*peak(z-30,33)-tip*7,
          z+tip*5+Math.min(1,z/52)*(-fold*28-edge*13-buckle*19+ridge*4)];
}
function damaged(f,base){
  const model=new Scene(f);container(model);
  // Torn folds in the roof, with a bright bare edge against an inset
  // dark strip. Both outer doors and all four lifting eyes are still sound.
  function patch(mat,pts,face){
    const vertices=pts.map(([u,v])=>face(u,v));
    const faces=[];for(let i=1;i<pts.length-1;i++)faces.push(0,i,i+1);
    model.nodes.push({name:'pod-crumple',material:mat,vertices,faces,bias:.1,axis:'x'});
  }
  const lid=(u,v)=>[centre+u,v,58.4];
  patch('graphite',[[6,-24],[20,-17],[29,-28],[34,-8],[43,7],[49,23],[27,19],[15,34],[15,15],[-1,8]],lid);
  patch('black',[[8,-18],[21,-8],[31,-11],[29,2],[41,14],[24,12],[18,23],[16,8],[6,4]],(x,y)=>[centre+x,y,60.9]);
  patch('rim',[[4,-16],[11,-17],[17,-3],[7,4],[12,-5]],(x,y)=>[centre+x,y,61.1]);
  patch('edge',[[18,24],[23,11],[41,14],[33,17],[25,15]],(x,y)=>[centre+x,y,61.3]);
  patch('graphite',[[-57,-33],[-45,-34],[-29,-22],[-20,-2],[-39,-17],[-53,-20]],lid);
  for(const s of [-1,1]){
    const wall=(u,v)=>[centre+u,s*48.1,v];
    patch('black',[[12,38],[42,48],[55,38],[43,35],[35,25],[27,34]],wall);
    patch('rim',[[23,23],[39,31],[51,30],[33,28],[22,17]],wall);
    patch('metal',[[-57,10],[-46,21],[-28,16],[-16,22],[-30,10],[-43,7]],wall);
    patch('dark',[[-64,33],[-43,42],[-24,45],[-42,35]],wall);
  }
  for(const n of model.nodes){
    if(n.name==='pod-eye' || n.name==='pod-eye-plate'){
      n.vertices=n.vertices.map(([x,y,z])=>[x,y,z+base]);
      continue;
    }
    const mid=n.vertices.reduce((s,p)=>s+p[0],0)/n.vertices.length-centre;
    if(n.name==='pod-top-rib' && mid>9 && mid<38)n.material='dark';
    else if(n.name==='pod-side-rib' && Math.abs(mid)>29)n.material='metal';
    else if(n.name==='pod-lid')n.material='joint';
    else if(n.name==='pod-box')n.material='metal';
    refine(n);
    n.vertices=n.vertices.map(p=>add(crush(p),[0,0,base]));
  }
  return model;
}
function draw(){
 const air=build(fleet.find(f=>f.name==='Trestle'));
 const fit=fitCamera(air),sling=damaged(air.f,4);
 const loose=damaged({deck:30,art:freight.canvas},0);
 const unit=geo.craneUnit*400/freight.canvas[1];
 for(const item of loose.nodes)item.vertices=item.vertices.map(([x,y,z])=>[(x-centre)*unit+200,y*unit,z*unit]);
 loose.f.deck=30*unit;
 for(const v of views){
   for(const [name,part,options,res] of [['DamagedPod',loose,{scale:1},4],['DamagedSling',sling,fit,5]]){
     const key=name+'_'+v;
     writeSVG('Cargo',key,render(part,v,key,res,options).hull);
   }
 }
}
if(require.main===module)draw();
module.exports={damaged};
