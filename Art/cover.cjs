/* A short run of illustrated flight posters, at in-game Mods menu aspect. */
'use strict';
const fs=require('node:fs'),path=require('node:path');
const {save,out,mod,fleet}=require('./draw.cjs'),{t}=require('./sheet.cjs');
const {Resvg}=require('@resvg/resvg-js'),geo=require('./Geometry.json');
const {picture,inner}=require('./Model/preview.cjs');
const read=f=>fs.readFileSync(path.join(out,'Vectors',f+'.svg'),'utf8');
const blades=Object.fromEntries(fleet.map(f=>[f.name,read('Rotors/'+f.name+'Rotor')]));
const title='font-family="DIN Condensed, Arial Narrow, Impact, sans-serif"';
const beginning=(w,h)=>'<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'" viewBox="0 0 '+w+' '+h+'" font-family="Avenir Next, Arial" stroke-linejoin="round" stroke-linecap="round">';
function write(src,id){
  save(path.join(out,'Print',id+'.svg'),src);
  let img=new Resvg(src,{font:{defaultFontFamily:'Arial'}}).render().asPng();
  save(path.join(mod,'About',id+'.png'),img);
}
let n=193;
function rand(){n=(n*16807)%2147483647;return n/2147483647}
function formation(name,x,y,width,angle,paint,opacity,bladeOpacity,phase=0){
  let f=fleet.find(f=>f.name===name);
  let a=picture(f,geo,blades,angle,{color:paint,id:name+'Poster',res:5,phase});
  return '<g opacity="'+opacity+'" transform="translate('+x+' '+y+') scale('+(width/400)+') translate(-270 -270)"><g stroke-linecap="round" stroke-linejoin="round" fill-rule="evenodd">'+a.body+'</g><g opacity="'+bladeOpacity+'">'+a.rotorArt+'</g></g>';
}
function ridge(points,color,pines=0){
 let d='M-10 910';
 for(let i=0;i<points.length-1;i++){
   let [x,y]=points[i],[X,Y]=points[i+1],step=pines?5:12;
   for(let q=x;q<X;q+=step){
     let z=y+(q-x)*(Y-y)/(X-x)+rand()*11;
     d+='L'+q+' '+Math.round(z);
     if(pines){
       let h=Math.round(pines*(rand()*.83+.26));
       d+='l'+(-h*.17)+' '+(-h*.22)+'h'+(h*.1)+'l'+(h*.09)+' '+(-h*.78)+'l'+(h*.13)+' '+(h*.78)+'h'+(h*.10)+'l'+(-h*.17)+' '+(h*.22);
     }
   }
 }
 return '<path d="'+d+'L1610 912Z" fill="'+color+'"/>';
}
function poster(){
 let s=beginning(1600,900);
 s+='<defs><linearGradient id="sky" x1="0" x2=".95" y1=".24" y2=".9"><stop stop-color="#203443"/><stop offset=".5" stop-color="#617e87"/><stop offset="1" stop-color="#b2b4a1"/></linearGradient><linearGradient id="sun" x1="0" x2="0" y1="0" y2="1"><stop stop-color="#ffd38d"/><stop offset="1" stop-color="#e38a4a"/></linearGradient></defs>';
 s+='<rect width="1600" height="900" fill="url(#sky)"/><circle cx="1234" cy="369" r="295" fill="url(#sun)"/>';
 s+='<path d="M903 331l107 -6h432l-71 6ZM1279 365l147 -14h174v9ZM1345 260l73 -10h177l-132 10ZM723 404l278 -19h184l-36 11Z" fill="#ffffff" opacity=".23"/>';
 s+=ridge([[-10,535],[128,489],[225,533],[450,484],[615,558],[793,486],[1040,604],[1195,549],[1407,570],[1610,481]],'#637982');
 s+=ridge([[-10,504],[180,551],[256,550],[599,629],[900,606],[1110,662],[1360,570],[1510,530],[1610,560]],'#425d67',13);
 s+=ridge([[-10,553],[253,597],[440,621],[714,712],[1000,725],[1160,708],[1345,648],[1440,652],[1610,597]],'#2f4a54',30);
 s+=ridge([[-10,638],[253,676],[403,737],[713,793],[875,772],[1220,815],[1360,792],[1610,696]],'#1b333d',49);
 s+=formation('Lantern',237,478,259,-13,'#cbd8d2',.67,.68,35);
 s+=formation('Gannet',460,608,368,-12,'#e1e2cf',.87,.70,23);
 s+=formation('Shrike',1078,456,925,-11,'#e5e2d3',1,.86,13);
 s+='<path d="M80 137L110 77H132L102 137ZM111 137L141 77H163L133 137Z" fill="#efb868"/>';
 s+=t(187,121,32,'VEHICLE FRAMEWORK','f3bf77',650,'letter-spacing="4.3"');
 s+=t(72,309,190,'LOW SKIES','fbf3dd',800,title+' letter-spacing="3.5"');
 s+=t(80,845,32,'HELICOPTERS','f3e7d2',650,'letter-spacing="6"');
 s+=t(1523,846,30,'RIMWORLD   /   1.7','e9c58d',600,'text-anchor="end" letter-spacing="3"');
 write(s+'</svg>','Preview');
}
function mark(){
 let s=beginning(256,256);
 s+='<circle cx="128" cy="128" r="120" fill="#24333b" stroke="#101c22" stroke-width="8"/><circle cx="128" cy="128" r="110" fill="none" stroke="#f3bd72" stroke-width="9"/>';
 let v=read('UI/Takeoff');
 s+='<g transform="translate(29 25) scale(1.53)">'+inner(v).replaceAll('#51c6e8','#efb868')+'</g>';
 write(s+'</svg>','ModIcon');
}
poster();mark();
