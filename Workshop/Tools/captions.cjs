/* Standalone SVG title strips for our recordings. Draw at final HD resolution. */
'use strict';
const {path,save,out,fleet,root,raster,rect,escape,cream,dark}=require('../../Art/Briefing/print.cjs');
const {Resvg}=require(path.join(out,'node_modules/@resvg/resvg-js'));
const all=require('../Gallery.json');
const folder=path.join(out,'Print','Captions');
function line(x,txt,fill,size,limit){
 const label=k=>'<text x="'+x+'" y="101" font-weight="700" fill="'+fill+'" font-family="Avenir Next, Arial" font-size="'+k+'">'+escape(txt)+'</text>';
 let box=new Resvg(root(1600,152,1600,152)+label(size)+'</svg>').getBBox();
 const actual=Math.floor(Math.min(size,size*limit/(box.width+6)));
 if(actual<54)throw new Error('Shorten '+txt);
 return label(actual);
}
for (const row of all.filter(i=>i.model)){
 const f=fleet.find(i=>i.name===row.model);
 const base=path.join(folder,row.file.replace('.gif',''));
 let svg=root(1600,152,1600,152)+rect(0,0,1600,152,dark);
 svg+=line(52,f.code+' '+f.name,cream,65,425);
 svg+=rect(515,40,3,72,'#587175');
 svg+=line(567,row.action,'#fff9e9',69,981);
 svg+='</svg>';
 save(base+'.svg',svg);
 save(base+'.png',raster(svg));
}
