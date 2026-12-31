/*
 * Vector primitives shared by the action buttons and the four kit portraits.
 * A layer is one silhouette. Its fill pieces touch without doubled seams.
 * Start a new layer only when two parts need to overlap in the thumbnail.
 */
'use strict';
const {writeSVG,save,out}=require('./draw.cjs'),{Resvg}=require('@resvg/resvg-js');
const ink='#060606';
let content='',back='',top='',grid=[],weight;
function paint(tag,attrs,c,edge,width=0){
  const element='<'+tag+' '+attrs,fill=width?'none':c;
  if(edge)back+=element+' fill="'+(width?'none':ink)+'" stroke="'+ink+'" stroke-width="'+(2*weight+width)+'"/>';
  top+=element+' fill="'+fill+'"'+(width?' stroke="'+c+'" stroke-width="'+width+'"':'')+'/>';
}
const p=(d,c,edge=false)=>paint('path','d="'+d+'"',c,edge);
const s=(d,c)=>p(d,c,true);
const l=(d,width,c,edge=false)=>paint('path','d="'+d+'"',c,edge,width);
const r=(x,y,w,h,c,edge=false,rad=0)=>paint('rect','x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+rad+'"',c,edge);
const e=(x,y,w,h,c,edge=false)=>paint('ellipse','cx="'+x+'" cy="'+y+'" rx="'+w+'" ry="'+h+'"',c,edge);
const circle=(x,y,rad,c,edge=false)=>e(x,y,rad,rad,c,edge);
function layer(transform=''){
  if(back||top)content+='<g'+(transform?' transform="'+transform+'"':'')+'>'+back+top+'</g>\n';
  back='';top='';
}
function group(transform,fn){layer();content+='<g transform="'+transform+'">\n';fn();layer();content+='</g>\n';}
function draw(dir,id,fn,w=3.45){
  content=back=top=''; weight=w; fn(); layer();
  const g='<g stroke-linecap="round" stroke-linejoin="round">'+content+'</g>';
  writeSVG(dir,id,'<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">\n<title>Low Skies • '+id+'</title>\n'+g+'</svg>\n');
  grid.push([id,g]);
}
function sheet(file,columns,slots=grid,cell=110){
  let h=cell*Math.ceil(slots.length/columns),w=cell*columns;
  let svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'"><rect width="100%" height="100%" fill="#232e38"/>';
  for(const [i,[key,g]] of slots.entries()){
    if(!key)continue;
    svg+='<g transform="translate('+((i%columns)*cell+cell*.04)+' '+(Math.floor(i/columns)*cell+cell*.04)+') scale('+(cell*.92/128)+')">'+g+'</g>';
  }
  save(out+'/Print/'+file+'.png',new Resvg(svg+'</svg>',{font:{loadSystemFonts:false}}).render().asPng());
}
module.exports={ink,p,s,l,r,e,circle,layer,group,draw,sheet};
