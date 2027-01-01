/* The door, colonists and their rifles are one continuous piece of our
 * RimWorld capture. Never substitute unrelated character art. */
'use strict';
const {fs,path,PNG,save,out,mod,G,pt,rect,pathD,root,raster,png,capture,wordmark,aircraft,inner,read,colors}=require('./print.cjs');
function cabin(a,id,shots=true){
 const [x,y]=a.points.doorRight;
 const crop=capture('Door-crew',430,445,181,137);
 const frame='M14 4H164L179 13V72L175 79H13L5 75V19Z';
 const guns='M38 61L44 51L66 73L71 73L75 79L72 81L95 112L87 116L64 88L58 100L51 99L55 87L37 70ZM111 62L117 53L138 73L145 76L146 83L168 111L161 117L136 89L133 99L126 97L129 87L112 70Z';
 let glass='<defs><clipPath id="'+id+'Window">'+pathD(frame,'white')+pathD(guns,'white')+'</clipPath></defs>';
 glass+=rect(3,3,175,74,'#131617','stroke="#060809" stroke-width="5" rx="8"');
 glass+=rect(5,5,170,7,'#8e9490','rx="3"');
 glass+=rect(5,12,22,55,'#1c1c1b');
 glass+=G('',png(crop,0,0,181,137),'clip-path="url(#'+id+'Window)"');
 glass+=pathD('M6 4H172Q178 4 178 9H6Z','#bec2b7');
 glass+=pathD('M8 7H169V9H8Z','#747977');
 glass+=pathD('M3 11H13V68H4Z','#252b28');
 glass+=rect(5,13,4,50,'#89908a');
 function shot(x,y,n,angle,size,far){
  const key=id+'Flash'+n;
  const light='<defs><radialGradient id="'+key+'"><stop stop-color="#fffdd5" stop-opacity=".93"/><stop offset=".18" stop-color="#ffcd5c" stop-opacity=".85"/><stop offset=".45" stop-color="#ff7923" stop-opacity=".55"/><stop offset="1" stop-color="#ff7016" stop-opacity="0"/></radialGradient></defs>';
  let fire=light+'<ellipse cx="22" cy="0" rx="64" ry="49" fill="url(#'+key+')"/>';
  fire+=pathD('M4 -2L'+far+' -.4L'+far+' .5L4 2Z','#ffc34e');
  fire+=pathD('M0 0L13 -5L-6 -23L24 -11L53 -38L37 -9L115 0L37 9L54 35L22 11L-3 20L11 4Z','#e97b19');
  fire+=pathD('M1 0L19 -4L5 -15L25 -7L43 -26L32 -5L96 0L32 5L42 22L20 6L6 13L16 2Z','#ffdc67');
  fire+=pathD('M1 0L20 -3L13 -8L25 -4L35 -15L30 -3L71 0L29 3L35 11L20 3Z','#fffce4');
  return G('translate('+x+' '+y+') rotate('+angle+') scale('+size+')',fire);
 }
 if(shots)glass+=shot(90,112,0,48,.85,321)+shot(163,113,1,47,.65,478);
 return G('matrix('+(a.c*.62)+' '+(a.s*a.t*.62)+' 0 '+(a.h*.62)+' '+x+' '+y+') translate(-90 -39)',glass);
}
// VF paint is illustrated here on the paintable faces. Each of the mesh
// parts used for glass or hardware is left outside the camouflage stencil.
function finish(id,skin,pattern){
 const visible=Array.from(skin.matchAll(/<path id="[^"]+" d="([^"]*)" [^>]+fill="url\(#([^)]*)\)"/g));
 const stencil=part=>visible.filter(m=>part.test(m[2])).map(m=>'<path d="'+m[1]+'" clip-rule="evenodd"/>').join('');
 const p=id+'Paint',g=id+'Glass';
 const clips='<defs><clipPath id="'+p+'">'+stencil(/-paint$/)+'</clipPath><clipPath id="'+g+'">'+stencil(/glass|pane/)+'</clipPath></defs>';
 const mottling=pathD('M31 134H94Q70 155 108 176T122 216Q93 220 92 241T71 258L58 278H43L56 247Q58 233 83 227T89 210T59 181Z M174 135L212 134Q214 160 193 181T191 209T201 243Q196 254 166 248T149 275L127 307H105L114 270Q111 252 137 245T153 219T153 190Q151 169 174 135Z M221 122H284L304 168Q291 195 300 202T334 226Q294 218 278 208T256 218T232 244Q222 231 233 205Q241 180 227 166Z M221 327L242 301Q258 292 289 297T326 267Q332 244 354 242Q369 244 375 230T395 219L425 237Q412 261 390 260Q347 258 348 283Q349 317 302 321L274 356Z M374 307T415 270L461 246L456 354H361Z',pattern===2?'#344630':'#37452f','opacity=".72"');
 const dunes=pathD('M60 129L125 130L141 195Q152 209 137 217Q126 223 134 231Q108 239 106 252L93 273L89 260Q99 231 113 227T113 196Z M190 300Q226 302 225 270L237 281Q248 299 217 310T186 333L174 318Z M322 115Q307 182 328 191T341 238Q347 219 367 219Q360 201 334 195T322 140Z M288 314Q316 313 343 302Q358 298 363 280T376 268Q395 279 385 306L314 357Z','#eeddb0','opacity=".56"');
 const paint=pattern?'<g clip-path="url(#'+p+')">'+mottling+(pattern===2?dunes:'')+'</g>':'';
 const shine=pathD('M219 155H455V210L378 220L334 206L293 217L226 211Z','#749fb0','opacity=".35"')+
 pathD('M313 179H341L282 245H261Z M348 179H356L297 245H290Z M398 190H422L365 258H340Z','#d4e4e6','opacity=".18"');
 const sunset=pathD('M292 263L441 243V247L300 266Z','#ffba70','opacity=".55"');
 return clips+paint+'<g clip-path="url(#'+g+')">'+shine+sunset+'</g>';
}

function artwork(opts={}){
 const id='Assault';
 const a=aircraft('Shrike',id,{yaw:13,elevation:12,phase:28,spin:true,res:6,paint:'#9fb381',...opts});
 const w=opts.width||1280,angle=opts.angle??-4;
 const [gx,gy]=a.points.mount;
 const gun=G(pt(gx-1,gy-5,.30)+' translate(-100 -100)',inner(read('Equipment/Belt')));
 const cabinArt=finish(id,a.skin,opts.pattern??1)+cabin(a,id);
 const bg=fs.readFileSync(path.join(__dirname,'Valley.png'));
 let body=png(bg,0,0,1600,900);
 body+=wordmark(800-(opts.title||155)*3.075,opts.top||36,opts.title||155);
 body+=a.place(opts.x||763,opts.y||535,w,angle,gun,cabinArt);
 return body;
}
function build(){
 const art=artwork();
 const svg=root(2560,1440)+art+'</svg>';
 save(path.join(out,'Print','Preview.svg'),svg);
 save(path.join(out,'Print','Cover.png'),raster(svg));
 const image=raster(root(1600,900)+art+'</svg>');
 const frame=PNG.sync.read(image);
 const bytes=PNG.sync.write(frame,{colorType:2,deflateLevel:9,deflateStrategy:1});
 if(bytes.length>1000000)throw new Error('Review the cover size before upload.');
 save(path.join(mod,'About','Preview.png'),bytes);
}
if(require.main===module)build();
module.exports={cabin,artwork,finish,build};
