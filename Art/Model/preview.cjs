/* Shared between the printed mod art and the offline inspection tool.
 * Every heading is projected from the original mesh, including the tail,
 * undercarriage, hoist and rotor attachment points. No sprite warping.
 */
'use strict';
const {build,container}=require('./aircraft.cjs');
const {fitCamera,render,camera,views}=require('./project.cjs');
const cache=new Map();
function make(f,loaded){
 const key=f.name+(loaded?'-pod':'');
 if(!cache.has(key)){
   let model=build(f);
   const fit=fitCamera(model);
   if(loaded && f.name==='Trestle')container(model,4);
   cache.set(key,{model,fit});
 }
 return cache.get(key);
}
function rgb(hex){
 return hex ? [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)) : undefined;
}
function inner(svg){return svg.replace(/^.*?<svg[^>]*>/s,'').replace(/<\/svg>\s*$/,'').replace(/<title>.*?<\/title>/s,'')}
function picture(f,geo,blades,heading,o={}){
 const {model,fit}=make(f,o.loaded);
 const key=o.id||f.name+'Proof';
 const span=o.span||540,res=o.res||2;
 const {cam,hull}=render(model,heading,key,res,{span,tint:rgb(o.color)});
 const unit=geo[f.name].unit*fit.scale;
 const diameter=f.rotor/unit;
 let rotorArt='',pivots=[];
 for(let [i,k] of ['rotor','rotor2'].entries()){
   if(!model.points[k])continue;
   const [x,y]=cam.point(model.points[k]);pivots.push([x,y]);
   let art=inner(blades[f.name]).replaceAll('ls'+f.name+'Rotor','ls'+key+'Rotor'+i);
   let turn=heading+(i?60:0)+(o.phase||0)*(i?-1:1);
   rotorArt+='<g transform="translate('+x+' '+y+') rotate('+turn+')"><g data-spin="'+(i?-1:1)+'"><g transform="scale('+(diameter/400)+') translate(-200 -200)">'+art+'</g></g></g>';
 }
 const points=Object.fromEntries(Object.entries(model.points).map(([k,p])=>[k,cam.point(p)]));
 let arms='';
 if(o.gear && o.hardware){
   if(f.mounts===1){
     // Carry the exported chin's small silhouette correction through
     // non-cardinal views without stepping between four game sprites.
     const g=geo[f.name];
     const correction=i=>{
       const v=views[i%4],p=camera(f,v,fit).offset(model.points.mount);
       return (g.views[v].mount[1]-p[1]*g.unit)/unit;
     };
     const step=(((heading+90)%360)+360)%360/90,lo=Math.floor(step);
     points.mount[1]-=correction(lo)*(1-step+lo)+correction(lo+1)*(step-lo);
   }
   o.gear.forEach((gun,i)=>{
     if(!gun || i>=f.mounts)return;
     const rail=i?points.mount2:gun==='Salvo' && points.podRail?points.podRail:points.mount;
     const sprite=(name,scale)=>'<g transform="scale('+scale/(unit*200)+') translate(-100 -100)">'+
       inner(o.hardware[name]).replaceAll('ls'+name,'ls'+key+i+name)+'</g>';
     arms+='<g data-mount="'+i+'" data-gun="'+gun+'" transform="translate('+rail[0]+' '+rail[1]+') rotate('+heading+')">'+
       sprite(gun,gun==='Salvo'?1.44:1.32)+sprite('Socket',1.48)+'</g>';
   });
 }
 return {body:arms+inner(hull),rotorArt,unit,span,pivots,points};
}
module.exports={make,inner,picture};
