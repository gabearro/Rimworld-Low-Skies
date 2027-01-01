/* Each hull is drawn on a 400-unit longitudinal grid. One backing group
   strokes the silhouette. No black keylines are baked between body panels. */
'use strict';
const fs=require('node:fs'),path=require('node:path');
const {Resvg}=require('@resvg/resvg-js');
const fleet=require('../Fleet.json');
const root=path.resolve(__dirname,'..'), mod=path.join(root,'Mod'), out=path.join(root,'Art');
function save(file,data){fs.mkdirSync(path.dirname(file),{recursive:true});fs.writeFileSync(file,data)}
let backing,faces,defs,next,lineWidth,uid;
const deep='292c2e';
// Hardware stays neutral under the vehicle's paint. The actual hull and
// pattern mask are generated in one pass by Model/project.cjs.
function grey(c){const v=Math.round(.27*parseInt(c.slice(0,2),16)+.56*parseInt(c.slice(2,4),16)+.17*parseInt(c.slice(4),16));return v.toString(16).padStart(2,'0').repeat(3)}
function fill(c){
 if(c==='none')return 'none';
 return c.startsWith('@')?'url(#'+uid+c.substring(1)+')':'#'+grey(c);
}
function paint(key,cs,hor=false){
  defs+='<linearGradient id="'+uid+key+'" x1="0" x2="'+(hor?1:0)+'" y1="0" y2="'+(hor?0:1)+'">'+cs.map((c,i)=>'<stop offset="'+(i/(cs.length-1)).toFixed(4)+'" stop-color="#'+grey(c)+'"/>').join('')+'</linearGradient>\n';
}
function begin(key,w){
 backing='';faces='';next=0;defs='';uid='ls'+key;lineWidth=w;
 paint('blade',['202020','282828','272727','181818'],true);
 paint('hub',['333333','242424','191919']);
 paint('body',['fafafa','dedede','dedede','a1a1a1']);
 paint('metal',['a3a6a0','777d7a','43484a']);
 paint('dark',['494d4d','343a3b','202326']);
}
function grp(name,draw,tr=''){
 const attrs=tr?' transform="'+tr+'"':'';
 backing+='<g'+attrs+'>\n';faces+='<g id="'+uid+'-'+name+'-'+(++next)+'"'+attrs+'>\n';
 draw();backing+='</g>\n';faces+='</g>\n';
}
function shape(tag,at,c,border=false,stroke=0){
 const head='<'+tag+' '+at;
 if(border)backing+=head+' fill="'+(stroke?'none':'#090909')+'" stroke="#090909" stroke-width="'+(2*lineWidth+stroke)+'"/>\n';
 faces+=head+(stroke?' fill="none" stroke="'+fill(c)+'" stroke-width="'+stroke+'"':' fill="'+fill(c)+'"')+'/>\n';
}
const p=(d,c,b=false)=>shape('path','d="'+d+'"',c,b),s=(d,c)=>p(d,c,true);
const l=(d,c,w,b=false)=>shape('path','d="'+d+'"',c,b,w);
const rect=(x,y,w,h,r,c,b=false)=>shape('rect','x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'"',c,b);
const oval=(x,y,rx,ry,c,b=false)=>shape('ellipse','cx="'+x+'" cy="'+y+'" rx="'+rx+'" ry="'+ry+'"',c,b);
const circ=(x,y,r,c,b=false)=>oval(x,y,r,r,c,b);
function vent(x,y,n,delta=6,h=12,tilt=2,col=deep){for(let i=0;i<n;i++)p('M'+(x+i*delta)+' '+y+'h'+(delta*0.54)+'l'+(-tilt)+' '+h+'h-'+(delta*0.54)+'Z',col)}
function finish(key,box,w,h){
 return '<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'" viewBox="'+box+'" stroke-linecap="round" stroke-linejoin="round">\n<title>Low Skies • '+key+'</title>\n<defs>'+defs+'</defs>\n<g id="'+uid+'-outline">'+backing+'</g>\n<g id="'+uid+'-paint">'+faces+'</g>\n</svg>\n';
}
const bladePath='M194 192L184 27L184 10L189 7H216L212 42L204 181L203 194Z',rotorClock={Lantern:43,Gannet:18,Trestle:22,Shrike:21,Kestrel:30};
function rotor(f){
 // A broad in-plane disc with a dark hub. Keep the opposite Kestrel head
 // offset by sixty degrees so the coaxial sets interleave at rest.
 const clock=rotorClock[f.name];
 for(let i=0;i<f.blades;i++)grp('blade',()=>{
   p(bladePath,'@blade');
   p('M184 10L189 7H216L215 10L189 11L190 40Z','414141');
   p('M196 184L195 132L199 175L202 187Z','151515');
   rect(192,163,14,13,2,'292929');
 },'rotate('+(i*360/f.blades+clock)+' 200 200)');
 circ(200,200,23,'141414');circ(200,200,20,'@hub');circ(200,199,8,'2a2a2a');
}
function writeSVG(dir,key,svg){
 save(path.join(out,'Vectors',dir,key+'.svg'),svg);
 // The Hangar and posters illustrate these actions. In game they use the
 // mouse or Vehicle Framework's own controls and need no extra textures.
 if(dir==='UI' && ['Takeoff','Move','Hover','Land','Depart','Panel','AutoMount'].includes(key))return;
 const raster=new Resvg(svg,{font:{loadSystemFonts:false}}).render();
 save(path.join(mod,'Textures','LowSkies',dir,key+'.png'),raster.asPng());
 return raster;
}
// Place the socket just inside the painted chin. The 3D chin anchor
// determines the longitudinal position. Sample the finished outline so
// the receiver tucks under the lip in each of the four VF projections.
function seatChin(raster,anchor,view,draw){
 const {width:w,height:h,pixels}=raster;
 const side=view==='east'||view==='west',rear=view==='north',x=anchor[0];
 const column=Math.round((.5+x/(side?draw[1]:draw[0]))*w);
 for(let row=0;row<h;row++){
   let y=rear?row:h-1-row;
   if(pixels[4*(y*w+column)+3]<125)continue;
   let edge=(.5-(y+.5)/h)*(side?draw[0]:draw[1]);
   let z=edge+(side?.012:rear?-.24:.12);
   return [x,Math.round(z*10000)/10000];
 }
 throw Error('Chin mount outside '+view+' hull');
}
function drawFleet(){
 const {views,render,fitCamera}=require('./Model/project.cjs');
 const {Scene}=require('./Model/geometry.cjs'),{build,container,freight}=require('./Model/aircraft.cjs');
 const geometry={};
 for(const f of fleet){
   const model=build(f),fit=fitCamera(model);
   const item=geometry[f.name]={views:{}};
   const length=f.visible || f.art[1]*.945;
   const projected=model.nodes.flatMap(node=>node.vertices.map(p=>p[0]));
   const stroke=1.23*400/(f.art[1]*20);
   const content=fit.scale*(Math.max(...projected)-Math.min(...projected))+stroke*2;
   const factor=length/content;
   item.draw=f.art.map(a=>Math.round(a/f.art[1]*400*factor*10000)/10000);
   item.unit=factor;
   if(f.name==='Trestle'){item.craneUnit=fit.scale*factor;item.freight={...freight};}
   for(const v of views){
      const key=f.name+'_'+v;
      const {cam,hull,mask}=render(model,v,key,5,fit);
      const skin=writeSVG('Hulls/'+f.name,key,hull);
      writeSVG('Hulls/'+f.name,key+'m',mask);
      let anchors=item.views[v]={};
      for(let [name,pos] of Object.entries(model.points))
         anchors[name]=cam.offset(pos).map(x=>Math.round(x*factor*10000)/10000);
      if(f.mounts===1)anchors.mount=seatChin(skin,anchors.mount,v,item.draw);
      if(f.name==='Trestle'){
        // Identical container geometry. On the aircraft, draw it below the
        // main spar. Its grip points sit under the four lifting clamps.
        const sling=new Scene(model.f); container(sling,4);
        const box=render(sling,v,'Sling_'+v,5,fit);
        writeSVG('Cargo','Sling_'+v,box.hull);
        const combined=new Scene(model.f);combined.nodes=[...model.nodes,...sling.nodes];
        save(path.join(out,'Vectors','Hulls',f.name,'Loaded_'+v+'.svg'),render(combined,v,'Loaded_'+v,4,fit).hull);
      }
   }
   begin(f.name+'Rotor',2.45);rotor(f);
   const px=Math.ceil(128*f.rotor/4)*4;
   writeSVG('Rotors',f.name+'Rotor',finish(f.name+' rotor','0 0 400 400',px,px));
   console.log(f.name,'• visible length',length.toFixed(2),'cells • live offsets',item.views.east.rotor);
 }
 // Leave transparent space for the projected height of the four eyes.
 let pod=new Scene({deck:30,art:freight.canvas});container(pod);
 // Collision checks for an airborne box need the outer edges of the
 // steelwork, independent of the footprint on older save files.
 geometry.Trestle.freight.span=[1,0].map(axis=>{
   const coords=pod.nodes.flatMap(n=>n.vertices.map(p=>p[axis]));
   return Math.round((Math.max(...coords)-Math.min(...coords))*1000)/1000;
 });
 const unit=geometry.Trestle.craneUnit*400/pod.f.art[1];
 for(let part of pod.nodes)part.vertices=part.vertices.map(([x,y,z])=>[(x-freight.center)*unit+200,unit*y,unit*z]);
 pod.f.deck=30*unit;
 for(let v of views)writeSVG('Cargo','Pod_'+v,render(pod,v,'Pod_'+v,4,{scale:1}).hull);
 save(path.join(out,'Geometry.json'),JSON.stringify(geometry,null,2)+'\n');
}
if(require.main===module)drawFleet();
module.exports={rotorClock,bladePath,begin,grp,shape,p,s,l,rect,oval,circ,vent,finish,writeSVG,save,drawFleet,root,out,mod,fleet};
