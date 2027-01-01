/* A short run of illustrated flight posters, at in-game Mods menu aspect. */
'use strict';
const fs=require('node:fs'),path=require('node:path');
const {save,out,mod}=require('./draw.cjs');
const {Resvg}=require('@resvg/resvg-js');
const {inner}=require('./Model/preview.cjs');
const read=f=>fs.readFileSync(path.join(out,'Vectors',f+'.svg'),'utf8');
const beginning=(w,h)=>'<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'" viewBox="0 0 '+w+' '+h+'" font-family="Avenir Next, Arial" stroke-linejoin="round" stroke-linecap="round">';
function write(src,id){
  save(path.join(out,'Print',id+'.svg'),src);
  let img=new Resvg(src,{font:{defaultFontFamily:'Arial'}}).render().asPng();
  save(path.join(mod,'About',id+'.png'),img);
}
function mark(){
 let s=beginning(256,256);
 s+='<circle cx="128" cy="128" r="120" fill="#24333b" stroke="#101c22" stroke-width="8"/><circle cx="128" cy="128" r="110" fill="none" stroke="#f3bd72" stroke-width="9"/>';
 let v=read('UI/Takeoff');
 s+='<g transform="translate(29 25) scale(1.53)">'+inner(v).replaceAll('#51c6e8','#efb868')+'</g>';
 write(s+'</svg>','ModIcon');
}
require('./Briefing/poster.cjs').build();
mark();
