/* Single-file aircraft viewer. Nothing in the HTML calls a server. */
'use strict';
const fs=require('node:fs'),path=require('node:path');
const {save,out,mod,fleet}=require('./draw.cjs'),{Resvg}=require('@resvg/resvg-js');
const {ship}=require('./sheet.cjs'),geometry=require('./Geometry.json');
const read=file=>fs.readFileSync(path.join(out,file),'utf8');
const png=b=>'data:image/png;base64,'+b.toString('base64');
const image=file=>png(fs.readFileSync(path.join(mod,file+'.png')));
const sprites={},icons={},thumbs={},hardware={};
for(const name of ['Belt','Hammer','Lance','Salvo','Socket'])
 hardware[name]=read('Vectors/Equipment/'+name+'.svg');
for(const f of fleet){
  sprites[f.name]=read('Vectors/Rotors/'+f.name+'Rotor.svg');
  let aspect=f.art[0]/f.art[1],w=225,h=w*aspect;
  let svg='<svg xmlns="http://www.w3.org/2000/svg" width="480" height="320" viewBox="0 0 240 160">'+
    ship(f,'east',5,84-h/2,w,false,0)+'</svg>';
  thumbs[f.name]=png(new Resvg(svg,{font:{loadSystemFonts:false}}).render().asPng());
}
for(const dir of ['UI','Icons','Refits'])for(const file of fs.readdirSync(path.join(mod,'Textures/LowSkies',dir))){
 if(file.endsWith('.png'))icons[file.slice(0,-4)]=image('Textures/LowSkies/'+dir+'/'+file.slice(0,-4));
}
for(const id of ['Takeoff','Move','Hover','Land','Depart']){
  icons[id]=png(new Resvg(read('Vectors/UI/'+id+'.svg'),{font:{loadSystemFonts:false}}).render().asPng());
}
let bundle='const models=(()=>{const parts={};const require=name=>parts[name];';
for(const id of ['geometry','aircraft','project','preview']){
  bundle+='\n{const module={exports:{}};\n'+read('Model/'+id+'.cjs')+'\nparts["./'+id+'.cjs"]=module.exports;}\n';
}
bundle+='return parts["./preview.cjs"];})();\n';
const python=process.env.PYTHON || (process.platform==='win32'?'python':'python3');
const workshop=JSON.parse(require('node:child_process').execFileSync(python,[path.join(out,'..','Tools','workshop.py')],{encoding:'utf8'}));
const data=JSON.stringify({fleet,geometry,sprites,icons,thumbs,hardware,workshop}).replaceAll('<','\\u003c');
const keys={FAVICON:image('About/ModIcon'),CSS:read('Hangar/hangar.css'),DATA:bundle+'const kit='+data+';',CODE:read('Hangar/hangar.js')};
let html=read('Hangar/template.html').replace(/\$(FAVICON|CSS|DATA|CODE)\$/g,(_,id)=>keys[id]);
let dest=process.argv[2]||path.join(out,'Print','Hangar.html');
save(dest,html);console.log('Hangar.html •',Buffer.byteLength(html),'bytes');
