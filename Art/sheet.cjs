const {save,out,mod,fleet}=require('./draw.cjs'),{Resvg}=require('@resvg/resvg-js'),fs=require('fs'),path=require('path');
const geo=require('./Geometry.json');
function ship(f,v,x,y,width,spinning=false,offset=0){
 const side=v==='east'||v==='west',r=f.art[0]/f.art[1],h=width*(side?r:1/r);
 const g=geo[f.name],unit=(side?width:h)/g.draw[1];
 const at=g.views[v];
 const d=unit*f.rotor;
 function embed(id,tx,w,h){
  let raw=fs.readFileSync(path.join(out,'Vectors',id+'.svg'),'utf8');
  return '<g transform="'+tx+'">'+raw.replace(/width="[^"]+" height="[^"]+"/,'width="'+w+'" height="'+h+'"')+'</g>';
 }
 let body=embed('Hulls/'+f.name+'/'+(f.name==='Trestle'?'Loaded':f.name)+'_'+v,'translate('+x+' '+y+')',width,h);
 function rotor(angle,anchor=at.rotor){let ox=x+width/2+anchor[0]*unit,oy=y+h/2-anchor[1]*unit;return embed('Rotors/'+f.name+'Rotor','translate('+ox+' '+oy+') scale(1 '+(1)+') rotate('+angle+') translate('+(-d/2)+' '+(-d/2)+')',d,d)}
 let rot=rotor(offset);if(f.name==='Kestrel')rot+=rotor(60-offset,at.rotor2);
 return body+'<g opacity="'+(spinning?.45:.97)+'">'+rot+'</g>';
}
const t=(x,y,n,s,col,b=500,extra='')=>'<text x="'+x+'" y="'+y+'" font-size="'+n+'" font-weight="'+b+'" fill="#'+col+'" '+extra+'>'+s+'</text>';
const render=(svg,file)=>{save(path.join(out,'Print',file+'.svg'),svg);save(path.join(out,'Print',file+'.png'),new Resvg(svg,{font:{defaultFontFamily:'Arial'}}).render().asPng())};
function sheet(){
 const rowHeights=[275,356,447,372,335], unit=38;
 let height=rowHeights.reduce((n,r)=>n+r,0)+244;
 let svg='<svg xmlns="http://www.w3.org/2000/svg" width="1728" height="'+Math.round(height*1.2)+'" viewBox="0 0 1440 '+height+'" font-family="Avenir Next, Arial"><rect width="1440" height="'+height+'" fill="#24333b"/>';
 svg+='<path d="M66 103L101 38H121L86 103ZM98 103L133 38H153L118 103Z" fill="#efb868"/>';
 svg+=t(178,108,93,'LOW SKIES','f2ebd8',800,'font-family="DIN Condensed, Arial Narrow" letter-spacing="2"');
 svg+=t(1370,66,23,'ROTORCRAFT   /   01–05','e6b570',650,'text-anchor="end" letter-spacing="3"');
 svg+=t(1370,101,21,'RimWorld    ·    Vehicle Framework','b6c4be',500,'text-anchor="end"');
 let start=145;
 for(let i=0;i<5;i++){
  const f=fleet[i],w=unit*geo[f.name].draw[1],h=unit*geo[f.name].draw[0],rh=rowHeights[i],cy=start+rh*.5,y=cy-125;
  svg+='<path d="M67 '+start+'H1373" stroke="#516169" stroke-width="1.7"/>';
  svg+='<path d="M67 '+start+'h62" stroke="#ebb962" stroke-width="5"/>';
  svg+=t(68,y+57,21,f.code+'      /      '+f.role.toUpperCase(),'e8b569',600,'letter-spacing="1.1"');
  svg+=t(65,y+128,61,f.name,'f1eadb',700);
  let crew='Pilot   +   gunner   +   '+f.doors+(f.doors>1?' shooters':' shooter');
  svg+=t(68,y+171,23,crew,'cfdbd6');
  svg+=t(68,y+209,21,f.cargo.toLocaleString('en-US')+' kg     /     '+f.mounts+(f.mounts===1?' mount':' mounts')+(f.winch?'     /     hoist':'')+'     /     '+f.art[1]+' cells','a9bfc2');
  const scale=22,topw=geo[f.name].draw[0]*scale,toph=geo[f.name].draw[1]*scale;
  const x=738-w/2+((f.name==='Lantern')?-9:0),z=cy-h/2+geo[f.name].views.east.rotor[1]*unit-1;
  svg+='<rect x="510" y="'+(start+12)+'" rx="8" width="500" height="'+(rh-24)+'" fill="none"/>';
  svg+='<ellipse cx="'+(x+w*.61)+'" cy="'+(z+h*.79)+'" rx="'+(w*.29)+'" ry="'+(h*.051)+'" fill="#0c1217" opacity=".34"/>';
  svg+=ship(f,'east',x,z,w,false,0);
  svg+=ship(f,'south',1205-topw/2,cy-toph/2-5,topw,false,0);
  start+=rh;
 }
 svg+='<path d="M67 '+start+'H1373" stroke="#516169" stroke-width="1.7"/>';
 svg+=t(68,start+51,19,'HULLS AT A COMMON SCALE','c2d3d5',600,'letter-spacing="1.5"');
 for(let i=0;i<5;i++)svg+='<rect x="'+(390+i*unit)+'" y="'+(start+36)+'" width="'+unit+'" height="12" fill="'+(i%2?'#7d939a':'#e3b067')+'"/>';
 svg+=t(601,start+51,19,'5 cells','c2d3d5',550);
 svg+=t(1372,start+51,19,'Grayscale hulls   /   Paint in Vehicle Framework','bfd2d4',500,'text-anchor="end"');
 svg+='</svg>';render(svg,'Flight-line');
}
if(require.main===module)sheet();
module.exports={ship,t,render,sheet};
