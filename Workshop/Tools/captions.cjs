/* Compact, movable SVG captions. Keep the shot, motion and aspect ratio intact. */
'use strict';
const {path,save,out,fleet,root,raster,rect,escape,cream,dark}=require('../../Art/Briefing/print.cjs');
const {Resvg}=require(path.join(out,'node_modules/@resvg/resvg-js'));
const all=require('../Gallery.json');
const folder=path.join(out,'Print','Captions');
const stage=root(1600,900);
function line(x,y,txt,fill,size,tracking=0){
 return '<text x="'+x+'" y="'+y+'" font-weight="700" fill="'+fill+'" font-family="Avenir Next, Arial" letter-spacing="'+tracking+'" font-size="'+size+'">'+escape(txt)+'</text>';
}
for(const row of all.filter(i=>i.model)){
 const f=fleet.find(i=>i.name===row.model);
 const base=path.join(folder,row.file.replace('.gif',''));
 const upper=line(28,53,(f.code+' '+f.name).toUpperCase()+(row.slow?'  ·  1/'+row.slow+'x':''),'#b6dadd',36,2);
 const lower=line(26,118,row.action,cream,56);
 const box=new Resvg(stage+upper+lower+'</svg>').getBBox();
 const width=Math.ceil(box.x+box.width+30);
 if(width>564)throw new Error('Shorten '+row.action);
 const x=row.corner.endsWith('right')?1568-width:32;
 const y=row.corner.startsWith('top')?30:722;
 const caption=rect(0,0,width,148,dark,'rx="9" opacity=".94"')+upper+lower;
 const svg=stage+'<g transform="translate('+x+' '+y+')">'+caption+'</g></svg>';
 save(base+'.svg',svg);
 save(base+'.png',raster(svg));
}
