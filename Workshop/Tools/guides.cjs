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
 left(49,91,title,68,740,cream,1160);
 add(kit.wordmark(1267,43,46,{fill:'#a6c4c6'}));
}
const plates=require('../Gallery.json').filter(row=>!row.source);
function guide(slug,title,fn){
 const row=plates.find(item=>item.file.slice(3)===slug+'.png');
 assert(row && row.title===title,slug+' missing or mislabeled in Gallery.json');
 const number=Number(row.file.slice(0,2));
 if(wanted.size&&!wanted.has(String(number)))return;
 slide=row.file.slice(0,-4);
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
 const hold=stock[name].cargo.toLocaleString('en-US')+' kg';
 text(x,y,code+' '+name+'  ·  '+hold,56,740,'middle',ink,limit);
 const f=stock[name];
 text(x,y+52,(2+f.cabin+f.stretchers)+' seats · '+role,46,560,'middle',teal,limit);
}
const names=['Shrike','Kestrel','Lantern','Gannet','Trestle'];
guide('Fleet','Seats and onboard cargo',()=>{
 r(0,132,1600,375,sand);
 for(const [n,x,y,w,role,ty,limit] of [
  ['Shrike',400,271,572,'4 door gunners',416,725],['Kestrel',1200,270,542,'2 weapon mounts',416,725],
  ['Lantern',266,645,461,'2 stretchers',804,480],['Gannet',800,645,475,'Amphibious',804,485],['Trestle',1334,645,478,'2,000 kg pod',804,475]]){
  group(n,()=>{fitIllustration(x,y<500?247:634,limit,197,()=>plain(n,x,y,w,'Fleet'+n,{bank:-4,elevation:12,open:n==='Shrike'}));label(n,x,ty,role,limit)});
 }
 line(0,507,1600,507);line(800,132,800,507);line(533,507,533,900);line(1067,507,1067,900);
});
guide('Raid','Raiding without landing',()=>{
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
 // This is the live Vehicle Framework strip while moving, including its fuel control.
 panel('Flight-controls',0,0,614,140,780,168,770);
 group('orbit',()=>{
  left(786,420,'2. Orbit',59,760,ink,740);
  lines(786,486,['Drag from center to rim.','Set direction with Q or E.','The pilot slows at the rim.'],46,54,751,'start');
 });
 line(776,642,1547,642);
 group('depart',()=>{
  left(786,720,'3. Fly home',59,760,ink,737);
  lines(786,788,['Press Stop to hover or use','Launch to fly straight home.'],46,55,747,'start');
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
guide('Combat','Door gunners and hardpoints',()=>comparison([
 {name:'Shrike',paint:(x,y,id)=>plain('Shrike',x,y,713,id,{open:true,elevation:12,bank:-3}),
  main:['Up to four armed passengers','fire through open doors.'],tip:['Ground fire can hit','the door gunners.']},
 {name:'Kestrel',paint:(x,y,id)=>{
   const a=art('Kestrel',id,{yaw:67,elevation:13,phase:36});
   const weapon=(key,loc)=>G(pt(loc[0],loc[1],.41)+' rotate(18) translate(-100 -100)',inner(read('Equipment/'+key)));
   add(a.place(x,y,680,-6,weapon('Belt',a.points.mount),weapon('Hammer',a.points.mount2)));
  },main:['One gunner operates','both weapon mounts.'],tip:['On auto, the guns prefer','different targets.']}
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
guide('Weapons','Aircraft weapons',()=>{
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
// Show a full-width detail from an actual game panel, at its original proportions.
function panel(file,sx,sy,sw,sh,x,y,width){
 const raw=fs.readFileSync(path.join(workshop,'Screens',file+'.png'));
 const {width:w,height:h}=PNG.sync.read(raw);
 assert(sx>=0&&sy>=0&&sx+sw<=w&&sy+sh<=h);
 add('<svg x="'+x+'" y="'+y+'" width="'+width+'" height="'+(width*sh/sw)+'" viewBox="'+[sx,sy,sw,sh].join(' ')+'" overflow="hidden">'+png(raw,0,0,w,h)+'</svg>');
}
guide('Hardpoints','Two ways to fit a gun',()=>{
 r(0,132,882,768,'#28464b');
 group('Hardpoints',()=>{
  fitIllustration(441,279,575,206,()=>plain('Kestrel',441,283,520,'LoadoutKestrel',{bank:-5,phase:38}));
  panel('Mixed',0,123,1119,248,0,410,882);
  lines(441,717,['A Borer cannon on the left.','A spare pistol on the right.'],49,63,797,'middle',600,cream);
 });
 group('Upgrade',()=>{
  icon('Icons/Lance',986,226,137);
  left(1083,241,'Aircraft weapon',54,700,ink,471);
  lines(929,339,['Open Customize. Select','a weapon for the mount,','then choose Upgrade.'],49,59,627,'start');
 });
 line(933,513,1550,513);
 group('ColonyGun',()=>{
  icon('UI/Fit',986,608,125);
  left(1083,622,'Colony gun',54,700,ink,467);
  lines(929,719,['Load a reusable ranged','weapon as cargo. Open','Fit weapons and select Fit.'],49,57,622,'start');
 });
});
guide('Tactics','Insert and extract a squad',()=>{
 r(0,132,702,768,'#28464b');
 group('Squad',()=>{
  const shot=fs.readFileSync(path.join(workshop,'Screens','Squad.png'));
  add(png(shot,46,170,610,688));r(46,858,610,5,gold);
 });
 group('Insert',()=>{
  icon('UI/Insert',834,224,132);
  left(956,242,'Insert squad',57,700,ink,570);
  lines(768,345,['Select your pawns and mark dry,','open ground. They land drafted,','one pawn per cell.'],49,58,782,'start');
 });
 line(763,508,1550,508);
 group('Extract',()=>{
  icon('UI/Extract',834,603,132);
  left(956,621,'Extract squad',57,700,ink,556);
  lines(768,728,['Hover within 6 cells in a Shrike','or Lantern, or 9 in a Gannet.','Keep each pawn in place.'],49,58,782,'start');
 });
});
guide('Rescue','Getting the wounded home',()=>comparison([
 {name:'Lantern',paint:(x,y,id)=>plain('Lantern',x,y,655,id,{bank:-4,phase:48}),
  main:['Hover within 6 cells.','Choose Hoist pawn.'],tip:['The Lantern carries','two stretchers.']},
 {name:'Gannet',water:true,paint:(x,y,id)=>plain('Gannet',x,y+8,708,id,{bank:-1,elevation:14}),
  main:['13 seats including the','crew and one stretcher.'],tip:['Land on shallow water or','lift a pawn from 9 cells away.']}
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
guide('Freight','Carry freight between maps',()=>{
 group('Trestle',()=>{
  r(0,132,809,126,'#28464b');
  text(404,187,'T-12 Trestle',52,700,'middle',cream,723);
  text(404,239,stock.Trestle.cargo+' kg onboard  +  '+balance.pod.capacity.toLocaleString('en-US')+' kg in the pod',44,600,'middle',pale,748);
  horizon(0,258,809,642,'dawn');
  fitIllustration(405,560,752,538,()=>add(suspended()));
 });
 for(const [i,[sym,title,body]] of [
  ['Freight','1. Pack freight',['Select the pod and','choose what to pack.']],
  ['Hook','2. Hook pod',['Hover within 7 cells','of the packed pod.']],
  ['Release','3. Lower pod',['Pick a clear 3 × 4 spot.','Click “Unload freight”.']]
 ].entries())group(sym,()=>{
  const cy=265+253*i;
  icon('UI/'+sym,920,cy,155);
  left(1033,cy-45,title,55,700,ink,525);
  lines(1034,cy+21,body,45,56,526,'start');
  if(i<2)line(856,388+253*i,1552,388+253*i);
 });
});
guide('Research','Where do I start?',()=>{
 r(0,132,1600,284,sand);
 group('Lantern',()=>{
  fitIllustration(271,272,447,219,()=>plain('Lantern',274,282,455,'RootLantern'));
  left(548,222,'Lantern rescue helicopter',58,700,ink,985);
  lines(551,301,['Use a high-tech research bench.','Build under Architect > Vehicles.'],51,62,983,'start');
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
guide('Refits','Airframe upgrades',()=>{
 r(0,132,1600,134,sand);
 left(52,191,'Park and open Customize. Install the cargo upgrade first.',48,600,ink,1490);
 left(52,244,'Research Helicopter refits to unlock the other two upgrades.',46,600,ink,1490);
 const columns=[42,302,774,1080];
 r(0,266,1600,102,'#dcd3b9');
 for(const [i,title] of ['Helicopter','Cargo upgrade','Reserve tank','Specialist upgrade'].entries()){
  left(columns[i],334,title,46,700,ink,(columns[i+1]||1600)-columns[i]-45);
 }
 const options={Shrike:['Mounted weapons','20% less aim time'],Kestrel:['World speed +1.4','Map speed ≈ +10%'],Lantern:['8-cell hoist'],Gannet:['11-cell hoist'],Trestle:['9-cell sling']};
 for(let i=0;i<5;i++){
  const y=368+106.4*i;
  if(i%2)r(0,y,1600,107,'#eee8d7');
  if(i)line(0,y,1600,y,keyline,2);
  const name=names[i],row=balance.kits[name].refits;
  group(name,()=>{
    left(42,y+70,name,47,700,ink,209);
    left(303,y+44,row[0].name,42,600,ink,423);
    left(303,y+89,'+'+row[0].amount+' kg',42,700,teal,422);
    icon('Refits/Tank',806,y+54,77);
    left(861,y+70,'+'+row[1].amount+' fuel',45,600,ink,177);
    icon('Refits/'+row[2].icon,1115,y+54,82);
    lines(1180,y+(options[name].length===2?45:69),options[name],44,47,395,'start');
  });
 }
 for(const v of columns.slice(1))line(v-34,266,v-34,900,keyline,2);
});
guide('Ammunition','Which rounds should I load?',()=>{
 r(0,132,744,610,'#28464b');
 group('NoCE',()=>{
  left(55,212,'Without CE',56,700,cream,655);
  lines(56,280,['Aircraft guns use steel.','Each rocket uses 10 chemfuel','or one high-explosive shell.'],46,55,635,'start',600,pale);
 });
 line(53,437,684,437,'#728986');
 group('Disabled',()=>{
  left(55,517,'CE ammo off',56,700,cream,656);
  lines(56,585,['No need to haul rounds','or rockets. Magazines','still take time to reload.'],46,55,638,'start',600,pale);
 });
 group('Enabled',()=>{
  left(790,220,'CE ammo on',56,700,ink,760);
  left(790,285,'Ammo for aircraft weapons',46,600,teal,759);
  for(const [i,[k,name,,,,ammo]] of guns.entries())group('Ammo'+k,()=>{
    const y=365+104*i;
    icon('Icons/'+k,856,y,130);
    left(952,y+15,name,44,700,ink,157);
    if(k==='Salvo')lines(1142,y-7,['57 mm direct-fire','rockets'],43,46,418,'start');
    else left(1142,y+15,ammo,44,600,ink,421);
  });
  r(0,742,1600,158,sand);
  text(800,807,'Pick a round from cargo with the reload button on the mount.',46,600,'middle',ink,1500);
  text(800,867,'Set spares with the gear icon. Open Ammo targets to edit all types.',46,600,'middle',teal,1500);
 });
});
guide('Ammo-targets','How ammo targets work',()=>{
 // The first complete row of the parked Kestrel's actual Ammo targets dialog.
 group('Parked',()=>{
  r(0,132,1600,306,'#15191d');
  panel('Ammo-targets',0,0,1356,259,0,132,1600);
 });
 const loaded=30,cargo=40,target=100,request=target-cargo;
 group('Example',()=>{
  r(0,438,1600,212,sand);
  for(const [x,count,label] of [[262,cargo,'Already in cargo'],[800,request,'Haulers bring'],[1338,target,'Cargo after loading']]){
   const color=x===1338?teal:ink;
   text(x,552,String(count),97,700,'middle',color,418);
   text(x,616,label,47,600,'middle',color,464);
  }
  text(531,567,'+',87,600,'middle',dim,128);
  text(1069,567,'=',87,600,'middle',dim,128);
  text(800,720,`You now have ${target} spare rounds and ${loaded} in the gun.`,51,700,'middle',ink,1500);
 });
 group('Restock',()=>{
  r(0,753,1600,147,'#28464b');
  text(800,812,`Choose “Save and load” to request ${request} rounds now.`,46,600,'middle',cream,1500);
  text(800,871,'Enable “Top up while parked at home” to refill as stock arrives.',44,600,'middle',pale,1500);
 });
});
// Keep the full-size comparison in the Workshop kit tied to fleet data.
if(output.some(row=>row.slide.endsWith('-Fleet'))){
 const {sheet}=require('../../Art/sheet.cjs');
 sheet();
 const base=fs.readFileSync(path.join(out,'Print','Flight-line.svg'),'utf8');
 let i=0;
 const annotated=base.replace(/(fill="#a9bfc2"[^>]*>)[^<]+/g,(_,tag)=>{
  const f=fleet[i++],hold=f.cargo.toLocaleString('en-US')+' kg';
  const mounts=f.mounts+(f.mounts===1?' mount':' mounts');
  if(f.name==='Trestle')return tag+hold+' onboard   ·   '+balance.pod.capacity.toLocaleString('en-US')+' kg pod';
  return tag+hold+'   ·   '+mounts+(f.winch?'   ·   '+f.winch+'-cell hoist':'');
 });
 assert.equal(i,fleet.length);
 save(path.join(workshop,'Screens','12-Flight-line.png'),new Resvg(annotated,{font:{defaultFontFamily:'Arial'}}).render().asPng());
}
if(!wanted.size)assert.equal(output.length,plates.length,'Missing illustrated guide');
if(output.some(row=>row.size>999999||row.overs.length))throw new Error('Review guide size or text bounds.');
