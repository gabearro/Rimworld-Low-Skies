/* Printed aircraft are projections of the same meshes as the in-game sprites.
 * Keep the camera, paint and any illustrative effects out of the texture atlas. */
'use strict';
const fs=require('node:fs'),path=require('node:path');
const {PNG}=require('pngjs');
const {Resvg}=require('@resvg/resvg-js');
const {save,out,mod,fleet}=require('../draw.cjs');
const {make,inner}=require('../Model/preview.cjs');
const {render}=require('../Model/project.cjs');
const geo=require('../Geometry.json');
const read=f=>fs.readFileSync(path.join(out,'Vectors',f+'.svg'),'utf8');
const colors={Shrike:'#a0b27a',Kestrel:'#8eb9ce',Lantern:'#ff6946',Gannet:'#ffb53b',Trestle:'#dee0d4'};
const dark='#172f38',ink='#19313a',pale='#faf4e5',cream='#fff0ce',gold='#ffbd60';
const G=(at,inside,extra='')=>'<g transform="'+at+'" '+extra+'>'+inside+'</g>';
const pt=(x,y,k=1)=>'translate('+x+' '+y+') scale('+k+')';
const pathD=(d,fill,attr='')=>'<path d="'+d+'" fill="'+fill+'" '+attr+'/>';
const rect=(x,y,w,h,fill,attr='')=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+fill+'" '+attr+'/>';
const escape=s=>s.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
const root=(w,h,viewW=1600,viewH=900)=>'<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="'+w+'" height="'+h+'" viewBox="0 0 '+viewW+' '+viewH+'" stroke-linejoin="round" stroke-linecap="round" fill-rule="evenodd">';
function raster(svg){return new Resvg(svg,{font:{defaultFontFamily:'Arial'}}).render().asPng()}
function png(bytes,x,y,w,h){
 return '<image x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" preserveAspectRatio="none" xlink:href="data:image/png;base64,'+bytes.toString('base64')+'"/>';
}
function capture(name,x,y,width,height){
 const frame=PNG.sync.read(fs.readFileSync(path.join(__dirname,name+'.png')));
 const area=new PNG({width,height});
 PNG.bitblt(frame,area,x,y,width,height,0,0);
 return PNG.sync.write(area);
}
// Hand-drawn wordmark. Convert to paths here so the lettering is identical on
// the Steam thumbnail, in the Mods menu and in the independent gallery panels.
const glyphs={
 L:[59,'M0 0H22V80H59V100H0Z'],
 O:[71,'M15 0H56L71 15V85L56 100H15L0 85V15ZM22 23V77L25 81H46L49 77V23L46 19H25Z'],
 W:[99,'M0 0H22L28 63L41 17H58L71 63L77 0H99L86 100H63L49.5 54L36 100H13Z'],
 S:[68,'M14 0H54L68 14V32H46V22L43 19H25L22 22V37L54 43L68 56V86L54 100H14L0 86V68H22V78L25 81H43L46 78V62L14 56L0 43V14Z'],
 K:[73,'M0 0H22V42L48 0H73L42 47L73 100H47L27 64L22 71V100H0Z'],
 I:[23,'M0 0H23V100H0Z'],
 E:[62,'M0 0H62V20H22V40H56V59H22V80H62V100H0Z'],
 ' ':[20,'']
};
function wordmark(x,y,h,{fill=cream}={}){
 let glyph='',pos=0;
 for(const c of 'LOW SKIES'){
  const [width,d]=glyphs[c];
  if(d)glyph+=G(pt(pos,0),pathD(d,fill));
  pos+=width+9;
 }
 return G(pt(x,y,h/100),glyph,'aria-label="Low Skies"');
}
const degrees=n=>n*Math.PI/180;
function aircraft(name,id,opt={}){
 const f=fleet.find(r=>r.name===name);
 const {model,fit}=make(f,opt.loaded);
 const yaw=degrees(opt.yaw??12),height=degrees(opt.elevation??18);
 const c=Math.cos(yaw),s=Math.sin(yaw),h=Math.cos(height),t=Math.sin(height);
 const span=480,A=span/2;
 function project([x,y,z]){
    const across=(x-200)*c-y*s,forward=(x-200)*s+y*c;
    return [A+across,A+forward*t-(z-60)*h,forward*h+(z-60)*t];
 }
 const tint=(opt.paint||colors[name]).match(/[a-f\d]{2}/ig).map(q=>parseInt(q,16));
 const {hull}=render(model,0,id,opt.res||4,{span,tint,project});
 const points=Object.fromEntries(Object.entries(model.points).map(([k,p])=>[k,project(p)]));
 const hub=points.rotor;
 const diameter=f.rotor/(geo[name].unit*fit.scale);
 const rotor=read('Rotors/'+name+'Rotor');
 let blades='';
 for(const [j,key] of ['rotor','rotor2'].entries()){
  if(!points[key])continue;
  const [x,y]=points[key],turn=(j?-1:1)*(opt.phase??31)+(j?60:0);
  let group='';
  const art=inner(rotor);
  const copies=opt.spin?[[-23,.08],[-14,.14],[-7,.21],[0,.91]]:[[0,.87]];
  for(let n=0;n<copies.length;n++){
   const [phase,amount]=copies[n];
   const symbol=art.replaceAll('ls'+name+'Rotor','ls'+id+'Blades'+j+'s'+n);
   group+=G('rotate('+(turn+phase*(j?-1:1))+') scale('+(diameter/400)+') translate(-200 -200)',symbol,'opacity="'+amount+'"');
  }
  blades+=G('translate('+x+' '+y+') scale(1 '+t+')',group);
 }
 // The in-game medical marking is neutral grey. Use the same blue as the
 // rescue gizmos on presentation art, independent of the VF paint colour.
 let skin=inner(hull).replace(/(<path id="[^"]+-rescue-stripe-\d+"[^>]+?)stroke="[^"]*"(.*?)fill="[^"]*"/g,'$1stroke="#2187b0"$2fill="#2187b0"');
 function place(x,y,width,angle=0,under='',over='',attrs=''){
  return G('translate('+x+' '+y+') rotate('+angle+') scale('+(width/400)+') translate(-240 -240)',under+skin+over+blades,attrs);
 }
 return {place,skin,points,project,blades,hub,diameter,c,s,h,t};
}
module.exports={fs,path,PNG,save,out,mod,fleet,read,colors,dark,ink,pale,cream,gold,G,pt,rect,pathD,escape,root,raster,png,capture,wordmark,aircraft,inner};
