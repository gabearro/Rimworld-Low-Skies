/* Rebuild the art from the editable meshes and symbol paths. Each pass gets
   fresh module state and reads the previous pass's completed outputs. */
'use strict';
const {execFileSync}=require('node:child_process');
const path=require('node:path');
for(const part of ['draw','impact-pod','wrecks','shadows','kit','cabin','winch','icons','portraits','refits','wash','tracks','sheet','controls','cover','hangar','check']){
  console.log('Low Skies  /  '+part);
  execFileSync(process.execPath,[path.join(__dirname,part+'.cjs')],{cwd:__dirname,stdio:'inherit'});
}
