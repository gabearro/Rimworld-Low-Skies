/* Build the stills from the actual mesh, equipment symbols and research data.
 * Coordinates are in a 1600 × 900 layout. Type and geometry render directly
 * at double size. The optional plates keep the entire editable SVG.
 */
'use strict';
const assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process');
const kit=require('../../Art/Briefing/print.cjs');
const {cabin,finish}=require('../../Art/Briefing/poster.cjs');
const {fs,path,PNG,save,out,fleet,read,dark,ink,pale,cream,gold,G,pt,rect,pathD,escape,root,raster,png,aircraft,inner}=kit;
const {Resvg}=require(path.join(out,'node_modules/@resvg/resvg-js'));
const workshop=path.resolve(__dirname,'..');
const report=path.join(out,'Print','Guides');
const balance=JSON.parse(execFileSync(process.env.PYTHON||'python3',[path.join(out,'../Tools/workshop.py')],{encoding:'utf8'}));
const stock=Object.fromEntries(fleet.map(f=>[f.name,f]));
const keyline='#c6bc9f',teal='#1e6169',dim='#43595a',pearl='#f8f3e7';
const paper='#f9f4e7',sand='#ece4d2',sans='Avenir Next, Helvetica Neue, Arial, sans-serif',cond='DIN Condensed, Helvetica Neue Condensed, Arial Narrow, Arial, sans-serif';
const wanted=new Set(process.argv.slice(2));
const output=[];
let body,serial=0,slide,words,scope;
const add=s=>body+=s;
const r=(...args)=>add(rect(...args));
const line=(x,y,X,Y,color=keyline,w=3)=>add(pathD('M'+x+' '+y+'L'+X+' '+Y,'none','stroke="'+color+'" stroke-width="'+w+'" stroke-linecap="butt"'));
const group=(key,fn)=>{
 const prior=scope;scope=key;
 add('<g id="'+key+'">');fn();add('</g>');scope=prior;
};
const sizes=new Map();
function measure(s,weight,font){
 const key=weight+font+s;
 if(sizes.has(key))return sizes.get(key);
 const doc=root(3500,220,3500,220)+'<text x="0" y="115" font-family="'+font+'" font-size="68" font-weight="'+weight+'">'+escape(s)+'</text></svg>';
 const box=new Resvg(doc,{font:{defaultFontFamily:'Arial'}}).getBBox();
 assert(box&&box.width>0,'Missing text '+s);
 const size=(box.x+box.width+Math.max(1,box.x))/68;
 sizes.set(key,size);
 return size;
}
function text(x,y,s,size=49,weight=600,anchor='middle',fill=ink,limit=1520,font=sans){
 weight=weight>=700?700:weight>=540?600:500;
 const metric=measure(s,weight,font);
 const actual=Math.min(size,Math.floor(limit/metric));
 const width=actual*metric;
 const left=x-(anchor==='middle'?width/2:anchor==='end'?width:0);
 if(actual<38||left<10||left+width>1590)console.log('REVIEW',slide,s,actual,Math.round(left),Math.round(left+width));
 words.push({group:scope,label:s,size:actual,left:Math.floor(left),right:Math.ceil(left+width),baseline:y});
 add('<text x="'+x+'" y="'+y+'" font-size="'+actual+'" font-family="'+font+'" font-weight="'+weight+'" text-anchor="'+anchor+'" fill="'+fill+'">'+escape(s)+'</text>');
}
const left=(x,y,s,size=47,weight=600,color=ink,limit=1460,font=sans)=>text(x,y,s,size,weight,'start',color,limit,font);
const lines=(x,y,list,size=48,dy=56,limit=742,align='middle',weight=550,color=ink)=>list.forEach((v,i)=>text(x,y+i*dy,v,size,weight,align,color,limit));
function icon(k,x,y,w){
 const data=read(k);
 const id='GuideIcon'+(++serial);
 const defIds=Array.from(data.matchAll(/ id="([^"]+)"/g)).map(m=>m[1]);
 let raw=inner(data);
 for(const key of defIds)raw=raw.replaceAll('id="'+key+'"','id="'+id+'-'+key+'"').replaceAll('url(#'+key+')','url(#'+id+'-'+key+')');
 const [,u,v]=data.match(/viewBox="0 0 ([\d.]+) ([\d.]+)"/);
 add(G(pt(x,y,w/u)+' translate('+(-u/2)+' '+(-v/2)+')',raw));
}
function art(name,id,opts={}){
 return aircraft(name,id,{elevation:15,yaw:12,phase:28,res:4,loaded:name==='Trestle',...opts});
}
function fitIllustration(x,y,w,h,draw){
 const prev=body;body='';draw();
 const image=body;body=prev;
 // Account for clipped camouflage paths, which can run past the silhouette.
 const pixels=PNG.sync.read(raster(root(1600,900)+image+'</svg>'));
 let l=1600,u=900,r=0,b=0;
 for(let j=0;j<900;j++)for(let i=0;i<1600;i++){
   if(pixels.data[4*(j*1600+i)+3]<32)continue;
   if(i<l)l=i;if(i>r)r=i;if(j<u)u=j;if(j>b)b=j;
 }
 assert(r>l&&b>u);
 const d=Math.min(w/(r-l+1),h/(b-u+1));
 const ox=(l+r+1)/2,oy=(u+b+1)/2;
 add(G(pt(x,y,d)+' translate('+(-ox)+' '+(-oy)+')',image,'data-art="'+scope+'"'));
}
function plain(name,x,y,width,id,opts={}){
 const a=art(name,id,opts);
 const open=name==='Shrike'&&!!opts.open;
 const over=(name==='Shrike'?finish(id,a.skin,1):'')+(open?cabin(a,id,!!opts.shoot):'');
 add(a.place(x,y,width,opts.bank??-3,'',over));
}
function horizon(x,y,w,h,style='dawn'){
 const aqua=style==='water';
 const a=aqua?['#789da2','#b9cebf','#f3deaa','#a0ac91','#738f85','#587878','#568289']:
 ['#839ea1','#ced1b6','#f9d59a','#a7aa8a','#808e71','#566f60','#445f54'];
 const id='Sky'+(++serial);
 const to=v=>Math.round(v*h);
 let s='<defs><linearGradient id="'+id+'" x1="0" x2="0" y1="0" y2="1"><stop stop-color="'+a[0]+'"/><stop offset=".47" stop-color="'+a[1]+'"/><stop offset=".76" stop-color="'+a[2]+'"/></linearGradient></defs>';
 s+=rect(0,0,w,h,'url(#'+id+')');
 s+='<circle cx="'+(.83*w)+'" cy="'+(.56*h)+'" r="'+(.135*h)+'" fill="#ffefbb"/>';
 for(const [side,v,far,level] of [[.06,.27,.39,.255],[.58,.44,.965,.419],[.68,.54,.886,.525],[.12,.6,.51,.574]]){
  s+=pathD('M'+side*w+' '+v*h+'L'+far*w+' '+level*h+'L'+(far-.053)*w+' '+(level+.018)*h+'Z','#fff2c3','opacity=".58"');
 }
 for(const [i,row] of [[.69,.55,.72,.65,.76,.62,.68,.59,.79,.69,.65],[.72,.79,.70,.78,.85,.77,.71,.75,.66,.68,.78],[.83,.87,.8,.86,.89,.83,.88,.84,.83,.73,.75],[.89,.88,.95,.94,.96,.93,.97,.89,.93,.9,.87]].entries()){
  if(aqua&&i===3)continue;
  const d=row.map((v,k)=>(k?'L':'M')+Math.round(k*w/10)+' '+to(v)).join(' ');
  s+=pathD(d+'V'+h+'H0Z',a[3+i]);
 }
 if(aqua){
  s+=rect(0,to(.805),w,to(.195)+1,'#589197');
  for(let i=0;i<20;i++)s+=pathD('M'+Math.round(w*(i*.153%1))+' '+(to(.817)+Math.round((i*.47%1)*.14*h))+'h'+(20+i*4)+'l-19 3Z',i%3?'#a2c6bd':'#d0d5b2','opacity=".7"');
 }
 add(G(pt(x,y),s));
}
function begin(title){
 body=root(3200,1800)+'<title>Low Skies • '+escape(title)+'</title>';
 words=[];scope='heading';
 r(0,0,1600,900,paper);r(0,0,1600,132,dark);
 add(kit.wordmark(52,36,60));
 text(1548,89,title,63,760,'end',cream,1015);
}
function guide(number,slug,title,fn){
 if(wanted.size&&!wanted.has(String(number)))return;
 slide=String(number).padStart(2,'0')+'-'+slug;
 begin(title);fn();
 const svg=body+'</svg>';
 save(path.join(report,slide+'.svg'),svg);
 const bytes=PNG.sync.write(PNG.sync.read(raster(svg)),{colorType:2,deflateLevel:8,deflateStrategy:0});
 save(path.join(workshop,'Gallery',slide+'.png'),bytes);
 save(path.join(report,slide+'.json'),JSON.stringify(words,null,2));
 const overs=words.filter(w=>w.size<38||w.left<8||w.right>1592);
 console.log(slide,bytes.length,'bytes, smallest type',Math.min(...words.map(w=>w.size)),overs.length?'CHECK':'OK');
 output.push({slide,size:bytes.length,overs});
}
function label(name,x,y,role,limit){
 const code=stock[name].code;
 text(x,y,code+' '+name,58,760,'middle',ink,limit);
 text(x,y+52,role,46,560,'middle',teal,limit);
}
const names=['Shrike','Kestrel','Lantern','Gannet','Trestle'];
guide(1,'Fleet','Meet the fleet',()=>{
 r(0,132,1600,375,sand);
 for(const [n,x,y,w,role,ty,limit] of [
  ['Shrike',400,271,572,'Four door shooters',416,725],['Kestrel',1200,270,542,'Two weapon mounts',416,725],
  ['Lantern',266,645,461,'Two rescue litters',804,480],['Gannet',800,645,475,'Shallow water landings',804,485],['Trestle',1334,645,478,'Detachable freight pod',804,475]]){
  group(n,()=>{fitIllustration(x,y<500?247:634,limit,197,()=>plain(n,x,y,w,'Fleet'+n,{bank:-4,elevation:12,open:n==='Shrike'}));label(n,x,ty,role,limit)});
 }
 line(0,507,1600,507);line(800,132,800,507);line(533,507,533,900);line(1067,507,1067,900);
});
guide(2,'Raid','Raiding without landing',()=>{
 // Crop the actual attack menu in the SVG. Match the upper and lower margins.
 const raw=fs.readFileSync(path.join(workshop,'Screens','Raid-menu.png'));
 r(0,132,729,768,'#28464b');
 group('launch',()=>{
  let img=png(raw,0,0,652,344);
  add(G(pt(38,178),img));
  r(38,518,652,5,gold);
  left(51,609,'1. Launch',60,750,cream,610);
  lines(52,690,['Choose Stay airborne','in the attack menu.','You arrive in a hover.'],49,62,626,'start',580,pale);
 });
 group('orbit',()=>{
  icon('UI/Orbit',876,301,182);
  left(1014,246,'2. Orbit',59,760,ink,490);
  lines(1014,320,['Choose a radius and','direction, then pick','a spot to circle.'],46,55,545,'start');
 });
 line(776,511,1547,511);
 group('depart',()=>{
  icon('UI/Depart',876,684,182);
  left(1014,623,'3. Leave map',59,760,ink,537);
  lines(1014,701,['Check your fuel and','crew, then pick your','destination.'],46,55,545,'start');
 });
});
function comparison(info){
 for(const [j,obj] of info.entries()){
  const x=400+800*j;
  group(obj.name,()=>{
    horizon(800*j,132,800,353,obj.water?'water':'dawn');
    const id=slide.replaceAll('-','')+obj.name;
    fitIllustration(x,307,726,304,()=>obj.paint(x,306,id));
    text(x,560,stock[obj.name].code+' '+obj.name,62,780,'middle',ink,735);
    lines(x,630,obj.main,48,55,738);
    line(x-68,732,x+68,732,'#ba903c',4);
    lines(x,790,obj.tip,48,56,735,'middle',620,teal);
  });
 }
 line(800,132,800,485,dark,6);line(800,485,800,900,keyline,4);
}
guide(4,'Combat','Who does the shooting?',()=>comparison([
 {name:'Shrike',paint:(x,y,id)=>plain('Shrike',x,y,713,id,{open:true,elevation:12,bank:-3}),
  main:['Up to four door shooters','can use their own guns.'],tip:['Open doors expose them','to fire from the ground.']},
 {name:'Kestrel',paint:(x,y,id)=>{
   const a=art('Kestrel',id,{yaw:23,elevation:19,phase:36});
   const weapon=(key,loc)=>G(pt(loc[0],loc[1],.41)+' translate(-100 -100)',inner(read('Equipment/'+key)));
   add(a.place(x,y,680,-6,weapon('Lance',a.points.mount),weapon('Salvo',a.points.mount2)));
  },main:['One gunner operates','both weapon mounts.'],tip:['Choose Fire rocket for one','shot per ready pod.']}
]));
function tableHeader(names,pos){
 r(0,132,1600,103,'#ded4ba');
 for(let i=0;i<names.length;i++)left(pos[i],200,names[i],47,740,ink,(pos[i+1]||1584)-pos[i]-25);
 for(let i=0;i<4;i++){
   const y=235+166*i;
   if(i%2)r(0,y,1600,166,'#ece6d4');
   if(i)line(0,y,1600,y,keyline,2);
 }
}
const guns=[
 ['Belt','Rill','Light belt gun','All five helicopters','Lantern','7.62 × 51 mm NATO'],
 ['Hammer','Rasp','Heavy gun','All except Lantern','Gannet','.50 BMG'],
 ['Lance','Borer','20 mm cannon','Shrike and Kestrel','Shrike','20 × 102 mm NATO'],
 ['Salvo','Thistle','Rocket pod','Shrike and Kestrel','Aircraft rockets','57 mm direct-fire rockets']
];
guide(7,'Weapons','Aircraft weapons',()=>{
 const pos=[46,570,1112];
 tableHeader(['In Customize','Fits on','Research'],pos);
 line(530,132,530,900,keyline);line(1079,132,1079,900,keyline);
 for(const [i,[key,n,type,fit,project]] of guns.entries())group(key,()=>{
   const y=317+i*166;
   icon('Icons/'+key,119,y,159);
   left(218,y-5,n,55,750,ink,279);
   left(218,y+48,type,44,570,teal,300);
   left(pos[1],y+17,fit,48,600,ink,478);
   left(pos[2],y+17,project,48,600,ink,455);
 });
});
guide(8,'Hardpoints','Two ways to fit a gun',()=>{
 r(0,132,882,768,'#28464b');
 group('Hardpoints',()=>{
  const shot=fs.readFileSync(path.join(workshop,'Screens','Hardpoints.png'));
  add(png(shot,40,178,802,473));r(40,651,802,5,gold);
  lines(441,742,['Try a cannon on the left and','a colony gun on the right.'],49,61,799,'middle',600,cream);
 });
 group('Upgrade',()=>{
  icon('Icons/Lance',986,226,137);
  left(1083,241,'Aircraft weapon',54,700,ink,471);
  lines(929,339,['Park and open Customize.','Pick a gun for the mount.','A mechanic installs it.'],49,59,627,'start');
 });
 line(933,513,1550,513);
 group('ColonyGun',()=>{
  icon('UI/Fit',986,608,125);
  left(1083,622,'Colony gun',54,700,ink,467);
  lines(929,719,['Load any reusable ranged','weapon into cargo. Pick a','mount in Fit weapons.'],49,57,622,'start');
 });
});
guide(9,'Tactics','Insert and extract a squad',()=>{
 r(0,132,702,768,'#28464b');
 group('Squad',()=>{
  const shot=fs.readFileSync(path.join(workshop,'Screens','Squad.png'));
  add(png(shot,46,170,610,688));r(46,858,610,5,gold);
 });
 group('Insert',()=>{
  icon('UI/Insert',834,242,160);
  left(968,251,'Insert squad',57,700,ink,570);
  lines(768,375,['Choose troops and mark a drop','zone. They land one at a time,','drafted and ready to fight.'],50,59,782,'start');
 });
 line(763,547,1550,547);
 group('Extract',()=>{
  icon('UI/Extract',834,651,151);
  left(968,661,'Extract squad',57,700,ink,556);
  lines(768,772,['Stay within 6 cells of a Shrike or','Lantern, or 9 cells of a Gannet.'],49,59,785,'start');
 });
});
guide(11,'Rescue','Getting the wounded home',()=>comparison([
 {name:'Lantern',paint:(x,y,id)=>plain('Lantern',x,y,655,id,{bank:-4,phase:48}),
  main:['Hover within 6 cells.','Choose Hoist pawn.'],tip:['The Lantern can take','two patients on litters.']},
 {name:'Gannet',water:true,paint:(x,y,id)=>plain('Gannet',x,y+8,708,id,{bank:-1,elevation:14}),
  main:['Ten seats in all, including','one rescue litter.'],tip:['Land on shallow water','or hoist from 9 cells.']}
]));
function suspended(){
 const {Scene}=require('../../Art/Model/geometry.cjs');
 const {freight,container}=require('../../Art/Model/aircraft.cjs');
 const {render}=require('../../Art/Model/project.cjs');
 const a=art('Trestle','MovingTrestle',{yaw:13,elevation:16,phase:32,loaded:false});
 const pod=new Scene(stock.Trestle);container(pod,-116);
 const model=inner(render(pod,0,'MovingContainer',5,{span:480,project:a.project}).hull);
 let lines='';
 for(const side of [-1,1])for(const end of [-1,1]){
  const x=freight.center+end*freight.eyeX,y=side*freight.eyeY;
  const [u,v]=a.project([x,y,68]),[xx,yy]=a.project([x,y,-58]);
  lines+='<path stroke="#223033" stroke-width="1.85" d="M'+u+' '+v+'L'+xx+' '+yy+'"/>';
  lines+='<path stroke="#e4ebd0" stroke-width=".34" d="M'+(u+.35)+' '+v+'L'+(xx+.35)+' '+yy+'"/>';
 }
 return a.place(401,422,785,0,lines+model,'');
}
guide(14,'Freight','Moving freight',()=>{
 group('Trestle',()=>{
  r(0,132,809,126,'#28464b');
  text(404,216,'T-12 Trestle',62,700,'middle',cream,723);
  horizon(0,258,809,642,'dawn');
  fitIllustration(405,560,752,538,()=>add(suspended()));
 });
 for(const [i,[sym,title,body]] of [
  ['Freight','1. Pack freight',['Build a freight pod. Load','up to '+balance.pod.capacity.toLocaleString('en-US')+' kg of goods.']],
  ['Hook','2. Hook pod',['Hover within 7 cells once','your pawns finish loading.']],
  ['Release','3. Lower pod',['Pick a clear 3 × 4 pad.','Choose Unload freight.']]
 ].entries())group(sym,()=>{
  const cy=265+253*i;
  icon('UI/'+sym,920,cy,155);
  left(1033,cy-45,title,55,700,ink,525);
  lines(1034,cy+21,body,45,56,526,'start');
  if(i<2)line(856,388+253*i,1552,388+253*i);
 });
});
guide(16,'Research','Where do I start?',()=>{
 r(0,132,1600,284,sand);
 group('Lantern',()=>{
  fitIllustration(271,272,447,219,()=>plain('Lantern',274,282,455,'RootLantern'));
  left(548,222,'Lantern rescue helicopter',58,700,ink,985);
  lines(551,301,['Research it at a high-tech bench.','Build under Architect > Vehicles.'],51,62,983,'start');
 });
 line(0,416,1600,416);line(834,416,834,900);
 group('Rotorcraft',()=>{
  left(54,504,'After the Lantern',54,700,teal,737);
  const items=['Gannet amphibious helicopter','Trestle heavy lift','Shrike assault helicopter','Helicopter refits'];
  for(const [i,n] of ['Gannet','Trestle','Shrike','Refits'].entries()){
   const y=571+i*85;
   group('Follow'+n,()=>{
    if(n==='Refits')icon('Refits/Rack',115,y,83);
    else fitIllustration(112,y,146,69,()=>plain(n,105,y,128,'Tree'+n,{elevation:10}));
    left(217,y+16,items[i],46,600,ink,583);
   });
  }
 });
 group('Assault',()=>{
  left(890,504,'After the Shrike',54,700,teal,660);
  group('FollowKestrel',()=>{
   fitIllustration(957,573,147,72,()=>plain('Kestrel',957,575,146,'TreeKestrel'));
   left(1062,590,'Kestrel attack helicopter',46,600,ink,503);
  });
  group('FollowRockets',()=>{
   icon('Icons/Salvo',959,657,137);left(1062,673,'Aircraft rockets',46,600,ink,486);
  });
  line(885,720,1549,720);
  lines(891,788,['Check each project for other','research and facilities you need.'],43,55,662,'start',550,dim);
 });
});
guide(17,'Refits','Airframe upgrades',()=>{
 r(0,132,1600,134,sand);
 left(52,191,'Park and open Customize. Fit the cargo supports first.',48,600,ink,1490);
 left(52,244,'Research Helicopter refits for the tank and specialist upgrade.',46,600,ink,1490);
 const columns=[44,393,768,1093];
 r(0,266,1600,102,'#dcd3b9');
 for(const [i,title] of ['Helicopter','Cargo supports','Reserve tank','Specialist upgrade'].entries()){
  left(columns[i],334,title,46,700,ink,(columns[i+1]||1600)-columns[i]-45);
 }
 const options={Shrike:['Mounted weapons','20% less aim time'],Kestrel:['World speed +1.4','Local speed ≈ +10%'],Lantern:['8-cell hoist'],Gannet:['11-cell hoist'],Trestle:['9-cell sling']};
 for(let i=0;i<5;i++){
  const y=368+106.4*i;
  if(i%2)r(0,y,1600,107,'#eee8d7');
  if(i)line(0,y,1600,y,keyline,2);
  const name=names[i],row=balance.kits[name].refits;
  group(name,()=>{
    left(46,y+70,name,47,700,ink,276);
    icon('Refits/Rack',435,y+54,85);
    left(512,y+70,'+'+row[0].amount+' kg',48,600,ink,205);
    icon('Refits/Tank',810,y+54,83);
    left(872,y+70,'+'+row[1].amount+' fuel',47,600,ink,178);
    icon('Refits/'+row[2].icon,1124,y+54,84);
    lines(1190,y+(options[name].length===2?45:69),options[name],44,47,384,'start');
  });
 }
 for(const v of columns.slice(1))line(v-34,266,v-34,900,keyline,2);
});
guide(18,'Ammunition','What ammo do I need?',()=>{
 r(0,132,744,768,'#28464b');
 group('NoCE',()=>{
  left(55,225,'Without CE',56,700,cream,655);
  lines(56,300,['Load one high-explosive','shell per rocket. The guns','need no loose ammo.'],46,55,635,'start',600,pale);
 });
 line(53,472,684,472,'#728986');
 group('Disabled',()=>{
  left(55,570,'CE ammo off',56,700,cream,656);
  lines(56,645,['No spare rounds or','rockets needed. Reloading','still takes time.'],46,55,638,'start',600,pale);
 });
 group('Enabled',()=>{
  left(790,220,'CE ammo on',56,700,ink,760);
  left(790,285,'Standard CE ammunition in cargo',46,600,teal,759);
  for(const [i,[k,name,,,,ammo]] of guns.entries())group('Ammo'+k,()=>{
    const y=365+104*i;
    icon('Icons/'+k,856,y,130);
    left(952,y+15,name,44,700,ink,157);
    if(k==='Salvo')lines(1142,y-7,['57 mm direct-fire','rockets'],43,46,418,'start');
    else left(1142,y+15,ammo,44,600,ink,421);
  });
  line(790,741,1556,741);
  lines(790,801,['Choose Ammo for each mount.','Set quantities in Ammo targets.'],44,53,754,'start',600,dim);
 });
});
if(output.some(row=>row.size>999999||row.overs.length))throw new Error('Review guide size or text bounds.');
