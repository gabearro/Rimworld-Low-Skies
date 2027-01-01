'use strict';
const $=id=>document.getElementById(id);
const {fleet,geometry,sprites,icons,thumbs,hardware}=kit;
const bench=kit.workshop,plans=Object.fromEntries(fleet.map(f=>[f.name,new Set()]));
const number=n=>n.toLocaleString('en-US',{maximumFractionDigits:1});
const trestle=fleet.find(f=>f.name==='Trestle'),podSpec=bench.pod;
const bracedCapacity=trestle.cargo+bench.kits.Trestle.refits[0].amount;
const loadouts={Lantern:['Belt'],Gannet:['Hammer'],Trestle:['Hammer'],Shrike:['Lance'],Kestrel:['Lance','Salvo']};
let station=0;
const cardinals=['N','NE','E','SE','S','SW','W','NW'];
const degrees=n=>((n%360)+360)%360;
const linkedAircraft=()=>fleet.find(f=>f.name.toLowerCase()===location.hash.slice(1).toLowerCase());
let aircraft=linkedAircraft()||fleet[3],heading=90,selected='#e4e6dc',page='hangar',spinning=false;
let paintTitle='Primer',spinAngle=0,lastTime=0,spinRequest=null,drag=null,scheduled=0,modelTag='';
const gunTypes=[
 ['Belt','Rill','Light belt gun',6.5],['Hammer','Rasp','Heavy gun',12],
 ['Lance','Borer','20 mm cannon',27],['Salvo','Thistle','Rocket pod',30]
];
const colors=[['Primer','#e4e6dc'],['Factory gray','#4b4b4b'],['Olive','#7b895b'],['Rescue','#e5a331'],['Coast','#3e768d']];
const pages=document.querySelectorAll('nav button');
function openPage(id){
  page=id;
  for(let button of pages){
    const active=button.dataset.page===id;
    $(button.dataset.page).hidden=!active;
    if(active)button.setAttribute('aria-current','page');else button.removeAttribute('aria-current');
  }
  document.title='Low Skies · '+Array.from(pages).find(b=>b.dataset.page===id).textContent;
  if(id==='workshop')showWorkshop();
  window.scrollTo(0,0);
  syncSpin();
}
for(let button of pages)button.onclick=()=>openPage(button.dataset.page);
function updateGear(){
  const fitted=loadouts[aircraft.name];
  for(const [i,b] of Array.from($('stations').children).entries()){
    b.setAttribute('aria-pressed',String(i===station));
    const mounted=gunTypes.find(g=>g[0]===fitted[i]);
    b.title=b.textContent+' wing · '+(mounted?mounted[1]:'Empty');
    b.setAttribute('aria-label',b.title);
  }
  for(const b of $('gear').children){
    const active=fitted[station]===b.dataset.weapon;
    b.setAttribute('aria-pressed',String(active));
    b.title=(active?'Remove ':'Fit ')+b.textContent+' · '+b.dataset.info;
    b.setAttribute('aria-label',b.title);
  }
}
for(const [i,b] of Array.from($('stations').children).entries()){
  b.onclick=()=>{station=i;updateGear()};
}
$('gear').onclick=e=>{
  const b=e.target.closest('button');
  if(!b)return;
  const fitted=loadouts[aircraft.name],id=b.dataset.weapon;
  const plan=plans[aircraft.name];
  plan.delete('gun'+station+fitted[station]);
  fitted[station]=fitted[station]===id?null:id;
  if(fitted[station])plan.add('gun'+station+id);
  updateGear();draw(false);
};
function showSpecs(){
  const f=aircraft;
  $('name').textContent=f.name;
  $('role').textContent=f.code+'  ·  '+f.role;
  $('description').textContent=f.name==='Trestle'?'A detachable freight pod hangs between the landing legs. Supplies for the crew travel in a separate onboard hold.':f.line;
  const facts=[
   ['Seats',(2+f.doors+f.cabin+f.litter)+' total · '+f.doors+' door '+(f.doors===1?'shooter':'shooters')],
   ['Onboard cargo',f.cargo.toLocaleString('en-US')+' kg'],
   ['Weapon mounts',f.mounts===2?'2 independent':'1'],
   ['Landing site',f.foot[0]+' × '+f.foot[1]+' cells']
  ];
  if(f.winch)facts.push(['Squad winch',f.winch+' cells'+(f.litter?' · '+f.litter+(f.litter===1?' litter':' litters'):'')]);
  else if(f.name==='Trestle')facts.push(['Freight pod','3 × 4 cells · '+number(podSpec.capacity)+' kg']);
  else facts.push(['Rotor span',f.rotor.toFixed(2)+' cells']);
  $('specs').innerHTML=facts.map(([term,value])=>'<div><dt>'+term+'</dt><dd>'+value+'</dd></div>').join('');
  station=0;
  $('stations').hidden=f.mounts===1;
  $('gear').innerHTML=gunTypes.filter(k=>k[3]<=f.massLimit).map(([id,name,type,mass])=>
    '<button data-weapon="'+id+'" data-info="'+type+' · '+mass+' kg"><img src="'+icons[id]+'" alt="">'+name+'</button>').join('');
  updateGear();
  $('podlabel').hidden=f.name!=='Trestle';
  for(let b of $('fleet').children)b.setAttribute('aria-pressed',String(b.dataset.name===f.name));
}
function selectPaint(value,name){
  selected=value.toLowerCase();paintTitle=name;
  $('paintName').textContent=name;
  for(let b of $('paints').querySelectorAll('button'))b.setAttribute('aria-pressed',String(paintTitle===b.title));
  $('customStroke').classList.toggle('selected',paintTitle===selected.toUpperCase());
  if($('custom').value!==selected)$('custom').value=selected;
  refresh();
}
for(let [name,color] of colors){
 let b=document.createElement('button');
 b.style.setProperty('--sample',color);b.setAttribute('aria-label',name);b.title=name;
 b.onclick=()=>selectPaint(color,name);$('paints').appendChild(b);
}
$('paints').insertAdjacentHTML('beforeend','<label title="Choose any paint color" id="customStroke"><input type="color" id="custom" aria-label="Custom paint" value="#e4e6dc"><svg width="20" height="20" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M3 16L4 12L14 2L18 6L8 16L3 17ZM11 5L15 9M6 3H2M4 1V5"/></svg></label>');
$('custom').oninput=e=>selectPaint(e.target.value,e.target.value.toUpperCase());
for(let f of fleet){
 let btn=document.createElement('button');
 btn.innerHTML='<img draggable="false" alt="" src="'+thumbs[f.name]+'"><span><small>'+f.code+'</small><b>'+f.name+'</b></span>';
 btn.dataset.name=f.name;btn.title=f.code+' '+f.name+' · '+f.role;
 btn.onclick=()=>{
   aircraft=f;showSpecs();draw(false);
   if(location.hash!=='#'+f.name)location.replace('#'+f.name);
 };
 $('fleet').appendChild(btn);
}
window.addEventListener('hashchange',()=>{
 const f=linkedAircraft();
 if(!f || f===aircraft)return;
 aircraft=f;showSpecs();draw(false);openPage('hangar');
});
function setHeading(value,fast=false){
 heading=degrees(Math.round(value));
 const direction=cardinals[Math.round(heading/45)%8];
 $('heading').textContent=String(heading).padStart(3,'0')+'° '+direction;
 $('needle').style.transform='rotate('+heading+'deg)';
 $('view').setAttribute('aria-valuenow',heading);
 $('view').setAttribute('aria-valuetext',aircraft.name+', '+heading+' degrees '+direction);
 for(let b of document.querySelectorAll('[data-dir]'))b.setAttribute('aria-pressed',String(+b.dataset.dir===heading));
 if(fast)refresh();else draw(false);
}
function art(res){
 const o={color:selected,loaded:$('pod').checked && aircraft.name==='Trestle',gear:loadouts[aircraft.name],hardware,res};
 const model=models.picture(aircraft,geometry,sprites,heading-90,o);
 return model.body+($('rotor').checked?model.rotorArt:'');
}
function refresh(){
 if(scheduled)return;
 scheduled=requestAnimationFrame(()=>{scheduled=0;draw(drag!=null)});
}
function draw(quick){
 const tag=[aircraft.name,heading,selected,quick,$('pod').checked,$('rotor').checked,...loadouts[aircraft.name]].join('-');
 if(tag===modelTag)return;
 modelTag=tag;
 const body=art(quick?1.12:3.3);
 const tail=aircraft.name==='Trestle'?2.4:2;
 $('model').innerHTML='<defs><radialGradient id="contact"><stop stop-color="#08161a" stop-opacity=".38"/><stop offset="1" stop-color="#08161a" stop-opacity="0"/></radialGradient></defs>'+
  '<ellipse cx="288" cy="'+(335+tail)+'" rx="177" ry="76" fill="url(#contact)" transform="rotate('+(heading-90)+' 270 292)"/>'+body;
 // Leave room for the aft-facing tail and a whole revolution of either rotor.
 $('model').setAttribute('viewBox',$('rotor').checked?'17 -5 506 506':'40 37 460 460');
 $('view').setAttribute('aria-valuetext',aircraft.name+', '+heading+' degrees');
 positionBlades();
}
function positionBlades(){
 for(let part of $('model').querySelectorAll('[data-spin]'))part.setAttribute('transform','rotate('+(spinAngle*Number(part.dataset.spin))+')');
}
function animate(t){
 if(lastTime)spinAngle=degrees(spinAngle+Math.min(50,t-lastTime)*.19);
 lastTime=t;positionBlades();
 spinRequest=requestAnimationFrame(animate);
}
function syncSpin(){
 if(spinRequest!=null)cancelAnimationFrame(spinRequest);
 lastTime=0;spinRequest=null;
 $('spin').setAttribute('aria-pressed',String(spinning));$('spin').querySelector('span').textContent=spinning?'Stop rotors':'Spin rotors';
 if(page==='hangar' && spinning && !document.hidden)spinRequest=requestAnimationFrame(animate);
}
document.addEventListener('visibilitychange',syncSpin);
$('spin').onclick=()=>{
 spinning=!spinning;
 if(spinning && !$('rotor').checked){$('rotor').checked=true;draw(false)}
 syncSpin();
};
$('rotor').onchange=()=>{
 if(!$('rotor').checked){spinning=false;syncSpin()}
 draw(false);
};
$('pod').onchange=()=>draw(false);
for(let b of document.querySelectorAll('[data-dir]'))b.onclick=()=>setHeading(+b.dataset.dir);
$('view').onpointerdown=e=>{
 if(!e.isPrimary || e.button!==0)return;
 drag={x:e.clientX,y:e.clientY,start:heading};
 $('view').setPointerCapture(e.pointerId);
};
$('view').onpointermove=e=>{
 if(!drag||!e.isPrimary)return;
 const angle=drag.start+(e.clientX-drag.x)*360/Math.max(300,$('view').clientWidth)+(drag.y-e.clientY)*.18;
 setHeading(angle,true);
};
$('view').onlostpointercapture=()=>{
 if(!drag)return;
 drag=null;
 const snap=Math.round(heading/90)*90;
 setHeading(Math.abs(heading-snap)<5?snap:heading);
};
$('view').onkeydown=e=>{
 let a=e.shiftKey?1:15;
 const next={ArrowLeft:heading-a,ArrowRight:heading+a,ArrowDown:heading-a,ArrowUp:heading+a,Home:0,End:359};
 if(Object.hasOwn(next,e.key)){e.preventDefault();setHeading(next[e.key])}
};
$('export').onclick=()=>{
 const tmp=document.createElementNS('http://www.w3.org/2000/svg','svg');
 for(let [key,value] of Object.entries({width:1620,height:1620,viewBox:'0 0 540 540','stroke-linecap':'round','stroke-linejoin':'round','fill-rule':'evenodd'}))tmp.setAttribute(key,value);
 tmp.innerHTML='<title>Low Skies · '+aircraft.code+' '+aircraft.name+' · '+heading+' degrees</title>'+art(5);
 for(let p of tmp.querySelectorAll('[data-spin]'))p.setAttribute('transform','rotate('+(spinAngle*Number(p.dataset.spin))+')');
 let body=new XMLSerializer().serializeToString(tmp);
 let link=document.createElement('a');link.download=aircraft.name+'-'+String(heading).padStart(3,'0')+'deg.svg';
 link.href=URL.createObjectURL(new Blob([body],{type:'image/svg+xml;charset=utf-8'}));
 document.body.append(link);link.click();link.remove();setTimeout(()=>URL.revokeObjectURL(link.href),4000);
};
showSpecs();setHeading(90);selectPaint(selected,paintTitle);

// In-game names are the headings here as well. Choose a picture to look up its conditions.
const rows=[
 ['Flight orders','Choose “Stay airborne” on the world map to arrive in a hover with the crew aboard.',[
  ['Takeoff','Start Engine','Board a pilot, finish work on the pad and fuel the helicopter. The engine button lifts you off, brakes while moving and lands while hovering.'],
  ['Move','Right-click','Right-click to fly and hover. Right-drag to set your arrival heading. Hold Shift to queue more stops.'],
  ['Hover','Stop','Press the engine button while moving or orbiting to cancel the route and brake to a hover. The engine stays on.'],
  ['Orbit','Orbit','Drag from the center to the rim or click both points. Use the rotation keys to change direction. The ring shows the route.'],
  ['Land','Turn off','Press the engine button while hovering to land here. Keep the entire footprint clear until touchdown.'],
  ['Depart','Launch','Choose a world destination on the ground or in flight. Only the crew and cargo aboard will leave. You can fly over the next map or choose an ordinary landing.']
 ]],
 ['Fire orders','A Kestrel with a cannon on the left and a rocket pod on the right. Select each weapon to aim it.',[
  ['Lance','L  Borer','Choose a hostile to track or a cell for one burst. The halt symbol clears the target. Untick automatic targeting to keep the gun from picking another. If both mounts carry guns, use Target with both mounts in the reload menu.'],
  ['Salvo','R  Thistle','Aim a pod manually. The pilot turns to line up the tube while keeping your course. With two pods, choose Fire both rocket pods from either reload menu. Each ready pod fires one rocket.'],
  ['Doors','Door fire','Open the doors and have riders fire their equipped guns. Only riders with a clear shot can fire.'],
  ['AutoDoors','Auto doors','Open the doors and engage visible hostiles between manual orders. Use Close doors to end exposure.'],
  ['Cease','Cease fire','Close the doors, cancel targets and reloads, and switch off automatic fire.']
 ]],
 ['Crew and doors','In flight, open Pawns to check your gunners. Cargo shows ammo targets and attached freight.',[
  ['Fit','Fit weapons','While parked, use Load cargo for a reusable ranged weapon. Choose Fit on a free mount and select the gun. Install aircraft weapons through Customize.'],
  ['Open','Open doors','Expose the door seats without giving a fire order. A ground shot from that side can hit the rider. Their armor still applies.'],
  ['Seal','Close doors','Pull riders inside and cancel door orders. Mounted weapons retain their targets.']
 ]],
 ['Squad winch','Hover within six cells in a Shrike or Lantern, or nine in a Gannet.',[
  ['Insert','Insert squad','Choose who leaves the cabin, then mark the drop zone. Each soldier arrives drafted on a separate cell. The pilot stays aboard.'],
  ['Extract','Extract squad','Choose nearby colonists. Hold each pickup cell until the harness arrives. The winch brings them back one at a time.'],
  ['Hoist','Hoist pawn','Pick up one colonist. Downed pawns travel on a litter and need a litter space or cabin seat. Other pawns wear a harness.'],
  ['Lower','Lower pawn','Choose a passenger and a dry, unroofed site. The pilot lines up the winch, then returns to the original hover.'],
  ['Winch','Hold winch','Hold a harness, litter or freight pod above the ground. Right-click a destination or choose Orbit. Use Stop to steady the load. Switch off to reel in.'],
  ['Abort','Stop lift / Stop squad','Clear the queue and reel in. A completed handoff stands. Anyone already picked up comes aboard safely.']
 ]],
 ['Freight','The Trestle can carry a packed or empty container.',[
  ['Freight','Pack freight','Select the pod on the ground, choose goods and let haulers finish packing. The empty frame weighs '+number(podSpec.frameMass)+' kg.'],
  ['CancelPack','Cancel packing','Cancel the hauling order and unload any items already packed.'],
  ['Hook','Hook pod','Hover within seven cells, or nine with a long sling. The pod has its own '+number(podSpec.capacity)+' kg limit. You can still carry '+number(trestle.cargo)+' kg onboard, or '+number(bracedCapacity)+' kg with bracing.'],
  ['Release','Lower pod','Choose a 3 × 4 or 4 × 3 pad within reach. Green means clear. An amber square marks the first blocked cell. Click to see why.'],
  ['Unpack','Unload freight','Select a grounded pod to place its contents beside it. Reuse the empty pod.']
 ]],
 ['Equipment','The gear sets a spare ammo target. Click the magazine bar to edit every type. Times assume normal game speed.',[
  ['Belt','Rill','Light belt gun · 6.5 kg · All five helicopters. One steel supplies four shots. The 75-round belt reloads in 2.4 s. With CE, the belt holds 200 rounds of 7.62 × 51 mm NATO and reloads in 7.8 s.'],
  ['Hammer','Rasp','Heavy gun · 12 kg · All except Lantern. One steel supplies two shots. The 50-round belt reloads in 2.4 s. With CE, it holds 100 rounds of .50 BMG and reloads in 7.8 s.'],
  ['Lance','Borer','Aircraft cannon · 27 kg · Shrike and Kestrel. Each shot uses one steel. The 30-round magazine reloads in 3.5 s. With CE, it holds 50 rounds of 20 × 102 mm NATO and reloads in 7.8 s.'],
  ['Salvo','Thistle','Rocket pod · 30 kg · Shrike and Kestrel. Each rocket uses 10 chemfuel or one high-explosive shell. The 16-shot pod reloads in 12.2 s. With CE, it holds 12 direct-fire 57 mm rockets and reloads in 7.2 s.'],
  ['FreightPod','Freight pod','Build the reusable pod in Vehicles after Trestle heavy lift. Payload is '+number(podSpec.capacity)+' kg.']
 ]]
];
for(const [title,sub,items] of rows){
 const group=document.createElement('section');group.className='group';
 group.innerHTML='<div><h2>'+title+'</h2><p>'+sub+'</p></div><div class="actions"></div><div class="advice" hidden aria-live="polite"></div>';
 const actions=group.querySelector('.actions'),advice=group.querySelector('.advice');
 for(const [id,label,description] of items){
   const b=document.createElement('button');b.setAttribute('aria-pressed','false');
   b.innerHTML='<img src="'+icons[id]+'" alt=""><span>'+label+'</span>';b.title=description;
   b.onclick=()=>{
     const close=b.getAttribute('aria-pressed')==='true';
     for(let other of actions.children)other.setAttribute('aria-pressed',String(other===b&&!close));
     advice.textContent=description;advice.hidden=close;
   };
   actions.append(b);
 }
 $('key').append(group);
}
$('iconSize').onchange=e=>$('key').style.setProperty('--size',e.target.value+'px');
// The bill is generated from the same material lists as the XML. A refit
// or gun counts once per selected item. Research counts once per project.
$('chooseGear').onclick=()=>{openPage('hangar');$('gear').querySelector('button').focus()};
const stockNames={
 Steel:'Steel',ComponentIndustrial:'Components',ComponentSpacer:'Advanced components',Plasteel:'Plasteel',
 Silver:'Silver',Gold:'Gold',Chemfuel:'Chemfuel',VVE_EngineBlock:'Engine blocks',
 VVE_CarAlternator:'Alternators',VVE_CarExhaust:'Exhausts',VVE_CarSuspension:'Suspensions',
 VVE_CarBattery:'Batteries',VVE_CarWiring:'Wiring',VVE_CarFuelTank:'Fuel tanks',VVE_CarTransmission:'Transmissions'
};
const otherTech={Machining:'Machining',MicroelectronicsBasics:'Microelectronics',BiofuelRefining:'Biofuel refining',
 Fabrication:'Fabrication',AdvancedFabrication:'Advanced fabrication',GasOperation:'Gas operation',
 Mortars:'Mortars',PrecisionRifling:'Precision rifling',Batteries:'Batteries',VVE_AerialVehicles:'Aerial vehicles'};
const capFirst=s=>s[0].toUpperCase()+s.slice(1);
for(const f of fleet){
 const b=document.createElement('button');
 b.dataset.plan=f.name;
 b.innerHTML='<img alt="" src="'+thumbs[f.name]+'"><span>'+f.name+'</span>';
 b.onclick=()=>{
   aircraft=f;showSpecs();draw(false);showWorkshop();
   if(location.hash!=='#'+f.name)location.replace('#'+f.name);
 };
 $('benchFleet').append(b);
}
function jobRows(f=aircraft){
 const rows=bench.kits[f.name].refits.map((d,i)=>({...d,id:'kit'+i,project:i?'LS_FieldRefits':f.project}));
 if(f.name==='Trestle')rows.push({...bench.pod,icon:'FreightPod',id:'pod',name:'Freight pod',desc:'Add '+number(podSpec.capacity)+' kg of separate storage. Even a full pod leaves the onboard hold free.'});
 loadouts[f.name].forEach((gun,index)=>{
   if(!gun)return;
   const d=bench.guns[gun];
   const position=f.mounts===2?(index===0?'Left hardpoint':'Right hardpoint'):'Hardpoint';
   rows.push({...d,icon:gun,id:'gun'+index+gun,desc:position+' · '+d.mass+' kg · '+capFirst(bench.research[d.project].name)});
 });
 return rows;
}
function showWorkshop(){
 const f=aircraft, rows=jobRows(),selected=plans[f.name];
 for(let b of $('benchFleet').children)b.setAttribute('aria-pressed',String(b.dataset.plan===f.name));
 $('planTitle').innerHTML='<div class="role">'+f.code+' · Construction '+f.construction+'</div><h2>'+f.name+' equipment</h2>'+
   '<p>Build the airframe in Vehicles. Open <b>Customize</b> while parked. Board the crew again after a refit.</p>';
 $('options').innerHTML=rows.map((d,i)=>(i===3?'<h3>Equipment</h3>':'')+
   '<label><input type="checkbox" value="'+d.id+'"><img alt="" src="'+icons[d.icon]+'"><span><b>'+d.name+'</b><small>'+d.desc+'</small></span></label>').join('');
 $('options').onchange=e=>{
   const {value:id,checked}=e.target;
   if(checked)selected.add(id);else selected.delete(id);
   if(checked && (id==='kit1'||id==='kit2'))selected.add('kit0');
   if(id==='kit0'&&!checked){selected.delete('kit1');selected.delete('kit2')}
   updateBill();
 };
 updateBill();
}
function updateBill(){
 const f=aircraft,selected=plans[f.name],extras=jobRows().filter(d=>selected.has(d.id));
 const source=$('costView').value,vve=source==='garage';
 const stages=[bench.kits[f.name],...extras],items={},projects=new Set(),requires=new Set();
 for(const cb of $('options').querySelectorAll('input'))cb.checked=selected.has(cb.value);
 function include(id){
    if(!id||projects.has(id))return;
    if(!bench.research[id]){requires.add(otherTech[id]);return}
    const prereq=vve&&id==='LS_RotaryFlight'?['Machining','VVE_AerialVehicles','Batteries']:bench.research[id].parents;
    for(const parent of prereq)include(parent);
    projects.add(id);
 }
 include(f.project);
 let work=0,assembly=0;
 for(const d of stages){
   for(const [name,n] of Object.entries(d[source]))items[name]=(items[name]||0)+n;
   work+=d.work;assembly+=d.assembly;
   include(d.project);
 }
 const total=Array.from(projects).reduce((sum,id)=>sum+bench.research[id].rp,0);
 const parts=Object.keys(stockNames).filter(name=>items[name]);
 const section=(title,desc)=>'<h3>'+title+'<strong>'+desc+'</strong></h3>';
 const line=(name,value)=>'<div><dt>'+name+'</dt><dd>'+number(value)+'</dd></div>';
 $('bill').innerHTML=section('Materials',f.name+' × 1')+
    '<dl>'+parts.map(name=>line(stockNames[name],items[name])).join('')+'</dl>'+
    '<p class="fine">'+(vve?'Use these parts with Vanilla Vehicles Expanded. Switch to total materials for their ingredients.':
    'Use these inputs without Vanilla Vehicles Expanded. With it, this is the total before making vehicle parts.')+
    ' Flight fuel and ammunition are separate.</p>'+
    section('Work',number(Math.round(work/60)))+
    (vve?'<dl>'+line('Assembly and equipment',Math.round(assembly/60))+line('Vehicle parts',Math.round(work/60)-Math.round(assembly/60))+'</dl>':'');
 const {payload,podCapacity}=freeCargo(f,extras);
 $('bill').innerHTML+=section('Onboard space left',number(payload)+' kg')+
    '<p class="fine">After the selected upgrades. Leave room for ammunition and guns loaded from the colony.</p>'+
    (podCapacity?section('Freight pod',number(podCapacity)+' kg')+
    '<p class="fine">The detachable pod has its own storage. Its '+number(podSpec.frameMass)+' kg frame takes up no cargo space.</p>':'');
 const projectList=Array.from(projects);
 $('path').innerHTML=section('Low Skies research',number(total)+' RP')+
    '<dl>'+projectList.map(id=>line(capFirst(bench.research[id].name),bench.research[id].rp)).join('')+'</dl>'+
    '<p class="fine">Base costs at industrial tech. Other prerequisites include '+Array.from(requires).join(', ')+'.</p>';
}
$('costView').onchange=updateBill;

function freeCargo(f,extras){
 const support=extras.find(d=>d.id==='kit0')?.amount||0;
 const gunMass=extras.reduce((n,d)=>n+(d.mass||0),0);
 const podCapacity=extras.some(d=>d.id==='pod')?podSpec.capacity:0;
 return {payload:f.cargo+support-gunMass,podCapacity};
}
const cargoChart=$('cargoChart');
let cargoMode='stock';
function compareHolds(mode){
 cargoMode=mode;
 const refs=bench.transports;
 const scale=Math.max(...refs.map(f=>f.cargo),...fleet.map(f=>f.cargo+bench.kits[f.name].refits[0].amount));
 const entries=refs.map(f=>({...f,ref:true,value:f.cargo}));
 for(const f of fleet){
   const parts=jobRows(f).filter(d=>plans[f.name].has(d.id));
   const value=mode==='stock'?f.cargo:mode==='rack'?f.cargo+bench.kits[f.name].refits[0].amount:freeCargo(f,parts).payload;
   entries.push({name:f.name,seats:2+f.doors+f.cabin+f.litter,cargo:f.cargo,value});
 }
 for(const b of cargoChart.querySelectorAll('[data-case]'))b.setAttribute('aria-pressed',String(b.dataset.case===mode));
 $('cargoMetric').textContent=mode==='plan'?'Cargo left':'Capacity';
 $('cargoNotes').textContent={
   stock:'Empty holds before installing weapons or cargo supports.',
   rack:'Onboard storage with cargo supports fitted to each Low Skies helicopter.',
   plan:'Onboard space after your selected upgrades. Allow room for ammunition and any colony guns.'
 }[mode];
 $('cargoRows').innerHTML=entries.sort((a,b)=>a.cargo-b.cargo).map(f=>
   '<tr data-model="'+f.name+'" class="'+(f.ref?'reference':f.name===aircraft.name?'chosen':'')+'">'+
   '<th scope="row">'+f.name+(f.ref?'<span class="refSource">VVE</span>':'')+'</th><td>'+f.seats+'</td>'+
   '<td><div><span class="scale" aria-hidden="true"><i style="width:'+100*f.value/scale+'%"></i></span>'+
   '<strong>'+number(f.value)+' kg</strong></div></td></tr>').join('');
}
$('compareCargo').onclick=()=>{compareHolds(cargoMode);cargoChart.showModal();cargoChart.scrollTop=0};
$('closeChart').onclick=()=>cargoChart.close();
for(const button of cargoChart.querySelectorAll('[data-case]'))button.onclick=()=>compareHolds(button.dataset.case);
cargoChart.addEventListener('click',e=>{
 if(e.target!==cargoChart)return;
 const b=cargoChart.getBoundingClientRect();
 if(e.clientX<b.left||e.clientX>b.right||e.clientY<b.top||e.clientY>b.bottom)cargoChart.close();
});
