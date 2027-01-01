/*
 * Orthographic camera at a fixed elevation. Compensate for foreshortening
 * on the ground plane so one RimWorld cell remains square. This also keeps
 * rotor discs circular and lets Vehicle Framework turn the blades in 2D.
 * A depth pass finds visible boundaries. We trace each visible face group
 * back into an editable SVG path with its own local material and gradient.
 */
'use strict';
const q=.62;
const views=['north','east','south','west'];
const turn={east:([x,y])=>[x-200,y],south:([x,y])=>[-y,x-200],west:([x,y])=>[200-x,-y],north:([x,y])=>[y,200-x]};
const fmt=v=>Math.round(v*100)/100;
function camera(f,v,fit={}){
 let side=v==='east'||v==='west',beam=f.art[0]/f.art[1]*400;
 let w=side?400:beam,h=side?beam:400,zero=f.deck||60,project=turn[v];
 // The editable hangar accepts an arbitrary heading in degrees clockwise
 // from east. Game exports still use the four explicit cardinal projections.
 if(typeof v==='number'){
  const ang=v*Math.PI/180,c=Math.cos(ang),s=Math.sin(ang);
  project=([x,y])=>[c*(x-200)-s*y,s*(x-200)+c*y];
  w=h=fit.span||480;side=Math.abs(c)>=Math.abs(s);
 }
 const point=a=>{
  if(fit.project)return fit.project(a); // Artwork for a poster can supply its own camera.
  let [x,y]=project(a);
  let s=fit.scale||1;return [x*s+w/2,h/2+s*(y+(zero-a[2])*q)+(fit.dy?.[v]||0),a[2]];
 };
 const offset=p=>{let [x,y]=point(p);return [fmt(x-w/2),fmt(h/2-y)]};
 return {point,offset,w,h,side,v,tint:fit.tint,px:Math.round(w*f.art[1]*.32),py:Math.round(h*f.art[1]*.32)};
}
// (Surface, body color mask, shade stops, gradient axis)
// Normalized paint values keep the highlight and modeling visible on a dark pattern.
const mats={
 skin:[true,[177,237,254,255,255,250,222,210,198,185,158],'l'],
 round:[true,[157,209,246,255,255,249,230,204,167],'l'],
 edge:[true,[146,180,215,223,195,152],'l'],
 deck:[true,[211,246,255,255,253,237,205],'l'],
 ledge:[true,[242,247,233,211,162],'v'],
 fin:[true,[251,240,217,187,154],'v'],
 band:[true,[152,188,213,225,222,197,162,143],'l'],
 frame:[true,[215,241,245,222,189,159],'v'],
 lip:[true,[250,255,243,216,184],'v'],
 white:[false,[239],'v'],
 glass:[false,[54,49,42,27,21],'r'],
 pane:[false,[56,50,40,31],'r'],
 rim:[false,[78,149,173,133,81],'v'],
 joint:[false,[142,159,165,122,84],'v'],
 metal:[false,[68,112,148,165,119,67],'l'],
 rubber:[false,[26,43,35,23],'v'],
 black:[false,[25,33,38,26],'r'],
 graphite:[false,[53,75,82,60,44],'l'],
 dark:[false,[69,81,73,53],'v'],
 vent:[false,[67,92,81],'v'],
 red:[true,[238],'v']
};
const gray=v=>'#'+Math.min(255,Math.round(v)).toString(16).padStart(2,'0').repeat(3);
// The freight pod is a separate RimWorld building. A new helicopter
// can hook it without changing either the metal finish or its contents.
const paintable=obj=>mats[obj.material][0] && !obj.name.startsWith('pod-');
function shade(obj,cam,key,defs){
 let [,stops,mode]=mats[obj.material];
 // Tint is optional and used only on the proof sheet and turntable.
 const tinted=cam.tint && paintable(obj);
 const color=tinted ? v=>'#'+cam.tint.map(k=>Math.round(k*v/255).toString(16).padStart(2,'0')).join('') : gray;
 if(stops.length===1)return color(stops[0]);
 const transverse=(obj.axis==='x')===cam.side;
 const vertical=mode==='v'||(mode==='l'&&(transverse||obj.axis==='z'));
 if(mode==='l'&&!vertical){
   if(obj.material==='skin')stops=[148,191,221,247,255,255,255,247,221,191,148];
   else stops=stops.concat(stops.slice(0,-1).reverse());
 }
 const rad=mode==='r',kind=rad?'radialGradient':'linearGradient';
 let attrs=rad?'cx=".4" cy=".4" r=".72"':vertical?'x1="0" x2="0" y1="0" y2="1"':'x1="0" x2="1" y1="0" y2="0"';
 const id=key+'-'+(rad?'o':vertical?'v':'h')+obj.material+'-'+stops.length+(tinted?'-paint':'');
 if(!defs[id])defs[id]='<'+kind+' id="'+id+'" '+attrs+'>'+stops.map((n,i)=>'<stop offset="'+(i/(stops.length-1)).toFixed(3)+'" stop-color="'+color(n)+'"/>').join('')+'</'+kind+'>';
 return 'url(#'+id+')';
}
function depthPass(scene,cam,res){
 const w=Math.ceil(cam.w*res),h=Math.ceil(cam.h*res);
 const pixels=new Uint16Array(w*h),depth=new Float32Array(w*h);depth.fill(-Infinity);
 let bounds=[Infinity,Infinity,-Infinity,-Infinity];
 scene.nodes.forEach((obj,i)=>{
   let verts=obj.vertices.map(a=>{
      let [x,y,z]=cam.point(a);
      bounds[0]=Math.min(bounds[0],x);bounds[1]=Math.min(bounds[1],y);
      bounds[2]=Math.max(bounds[2],x);bounds[3]=Math.max(bounds[3],y);
      return [x*res-.5,y*res-.5,z+obj.bias];
   });
   for(let j=0;j<obj.faces.length;j+=3){
      const a=verts[obj.faces[j]],b=verts[obj.faces[j+1]],c=verts[obj.faces[j+2]];
      const x0=Math.max(0,Math.ceil(Math.min(a[0],b[0],c[0]))),x1=Math.min(w-1,Math.floor(Math.max(a[0],b[0],c[0])));
      const y0=Math.max(0,Math.ceil(Math.min(a[1],b[1],c[1]))),y1=Math.min(h-1,Math.floor(Math.max(a[1],b[1],c[1])));
      const u=b[0]-a[0],v=b[1]-a[1],s=c[0]-a[0],t=c[1]-a[1];
      const det=u*t-v*s;if(Math.abs(det)<.00001)continue;
      for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){
         let dx=x-a[0],dy=y-a[1],i1=(dx*t-s*dy)/det,i2=(u*dy-dx*v)/det;
         if(i1< -1e-6||i2< -1e-6||i1+i2>1.000001)continue;
         let z=a[2]+(b[2]-a[2])*i1+(c[2]-a[2])*i2,k=y*w+x;
         if(z>depth[k]){depth[k]=z;pixels[k]=i+1}
      }
   }
 });
 return {w,h,pixels,bounds};
}
function edges(pass,total){
 const {w,h,pixels}=pass;
 let list=Array.from({length:total+1},()=>new Map()),stride=w+1;
 function push(id,a,b){
   let o=list[id],old=o.get(a);
   if(old===undefined)o.set(a,b);else if(Array.isArray(old))old.push(b);else o.set(a,[old,b]);
 }
 function edge(a,b,f,t){
    if(a)push(a,f,t);
    if(b)push(b,t,f);
    if(!a||!b)push(0,a?f:t,a?t:f);
 }
 for(let y=0;y<=h;y++)for(let x=0;x<=w;x++){
   let i=y*w+x,j=i+y,k=x===w||y===h?0:pixels[i];
   let l=x===0||y===h?0:pixels[i-1],u=y===0||x===w?0:pixels[i-w];
   if(k!==l)edge(k,l,j+stride,j);
   if(k!==u)edge(k,u,j,j+1);
 }
 return list;
}
function simplify(p,eps){
  let keep=new Uint8Array(p.length);
  function split(a,b){
    let [x,y]=p[a],u=p[b][0]-x,v=p[b][1]-y,d=Math.hypot(u,v),best=eps,ind;
    for(let i=a+1;i<b;i++){
      let m=p[i][0]-x,n=p[i][1]-y,t=d?Math.min(1,Math.max(0,(m*u+n*v)/(d*d))):0;
      let dist=Math.hypot(m-t*u,n-t*v);
      if(dist>best){ind=i;best=dist;}
    }
    if(ind){keep[ind]=1;split(a,ind);split(ind,b);}
  }
  keep[0]=1;split(0,p.length-1);
  return p.filter((_,k)=>keep[k]);
}
function trace(map,stride,res){
 let d='';
 for(let [start] of map){
    let k=start,points=[],p;
    do{
       points.push([k%stride/res,Math.floor(k/stride)/res]);
       let next=map.get(k);
       if(next===undefined)throw new Error('Open outline');
       if(Array.isArray(next)){
          const forward=k-p,right=forward===1?stride:forward===-1?-stride:forward===stride?-1:1;
          const i=next.indexOf(k+right);
          next=next.splice(i===-1?0:i,1)[0];
          if(!map.get(k).length)map.delete(k);
       }else map.delete(k);
       p=k;k=next;
    }while(k!==start);
    if(points.length<res*2.35)continue;
    const ring=points.slice(),n=ring.length;
    points=ring.map((a,i)=>a.map((v,j)=>(v*3+ring[(i+1)%n][j]*2+ring[(i+2)%n][j]+ring[(i+n-1)%n][j]*2+ring[(i+n-2)%n][j])/9));
    points.push(points[0]);
    const b=simplify(points,Math.max(.18,.79/res)),m=b.length;
    if(m<3)continue;
    const xy=a=>fmt(a[0])+','+fmt(a[1]);
    const corner=(a,b)=>a.map((v,i)=>v+(b[i]-v)*Math.min(.5,.8/(Math.hypot(b[0]-a[0],b[1]-a[1])||1)));
    d+='M'+xy(corner(b[0],b[m-1]));
    for(let j=0;j<m;j++){
       if(j)d+='L'+xy(corner(b[j],b[j-1]));
       d+='Q'+xy(b[j])+' '+xy(corner(b[j],b[(j+1)%m]));
    }
    d+='Z';
 }
 return d;
}
function fitCamera(scene){
 let f=scene.f,dy={},scale=1,clear=6;
 const bound={};
 // One scale for all four cameras. Move the frame only enough to avoid clipping.
 for(let v of views){
   const cam=camera(f,v),half=cam.h*.5;
   let a=Infinity,b=-Infinity,r=0;
   for(let obj of scene.nodes)for(let p of obj.vertices){
      let [x,y]=cam.point(p);a=Math.min(a,y-half);b=Math.max(b,y-half);r=Math.max(r,Math.abs(x-.5*cam.w));
   }
   scale=Math.min(scale,(cam.h-2*clear)/(b-a),(.5*cam.w-clear)/r);
   bound[v]=[a,b,half];
 }
 for(let v of views){
    let [a,b,h]=bound[v];dy[v]=Math.min(h-clear-b*scale,Math.max(-h+clear-a*scale,0));
 }
 return {scale,dy};
}
function render(scene,v,key,res=4,fit){
 const cam=camera(scene.f,v,fit||fitCamera(scene)),pass=depthPass(scene,cam,res),parts=edges(pass,scene.nodes.length);
 let defs={},id='ls'+key,stroke=1.23*400/(scene.f.art[1]*20),lines='',masks='';
 const outside=trace(parts[0],pass.w+1,res),fmtPath=(name,path,c,width)=>'<path id="'+name+'" d="'+path+'" stroke="'+c+'" stroke-width="'+fmt(width)+'" fill="'+c+'"/>\n';
 let base=fmtPath(id+'-outline',outside,'#090909',stroke*2);
 for(let i=1;i<parts.length;i++){
    let obj=scene.nodes[i-1],path=trace(parts[i],pass.w+1,res);
    if(!path)continue;
    let color=shade(obj,cam,id,defs),name=id+'-'+obj.name+'-'+i;
    lines+=fmtPath(name,path,color,.56);
    if(paintable(obj))masks+=fmtPath(name+'m',path,'#ff0000',.41);
 }
 let start='<svg xmlns="http://www.w3.org/2000/svg" width="'+cam.px+'" height="'+cam.py+'" viewBox="0 0 '+cam.w+' '+cam.h+'" stroke-linecap="round" stroke-linejoin="round" fill-rule="evenodd">\n<title>Low Skies • '+key+'</title>\n';
 return {cam,hull:start+'<defs>'+Object.values(defs).join('\n')+'</defs>\n'+base+lines+'</svg>\n',
    mask:start+'<rect width="100%" height="100%" fill="#000000"/>\n'+masks+'</svg>\n',bounds:pass.bounds.map(fmt)};
}
// Vertical projection of the same mesh used for the vehicle. Keep the
// hull and cargo independent of the current oblique viewing direction.
function planOutline(scene,scale){
 const h=400,w=scene.f.art[0]/scene.f.art[1]*h,res=3;
 const cam={w,h,point:([x,y,z])=>[w/2+y*scale,h/2-(x-200)*scale,z]};
 const pass=depthPass(scene,cam,res),parts=edges(pass,scene.nodes.length);
 return {w,h,path:trace(parts[0],pass.w+1,res)};
}
module.exports={views,camera,render,q,fitCamera,planOutline};
