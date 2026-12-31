/* Labelled reference plate, built from the same vector sources as the game. */
'use strict';
const fs=require('fs'),path=require('path'),{out}=require('./draw.cjs'),{t,render}=require('./sheet.cjs');
const rows=[
 ['01   /   FLIGHT','Flight orders',['Choose “Stay airborne” on arrival.','Leave map flies out without landing.'],
  'Takeoff:Lift off','Move:Fly to','Hover:Hover','Orbit:Orbit','Land:Land','Depart:Leave map'],
 ['02   /   COMBAT','Fire orders',['The red sight assigns a target.','The flash toggles automatic fire.'],
  'Mount:Mount fire','AutoMount:Auto mounts','Doors:Door fire','AutoDoors:Auto doors','Rocket:Fire rocket','Cease:Cease fire'],
 ['03   /   CABIN','Crew and doors',['Ground fire can hit exposed riders.','Mounts work with the doors shut.'],
  'Fit:Fit weapons','Panel:Crew panel','Open:Open doors','Seal:Close doors'],
 ['04   /   RESCUE','Rescue hoist',['Use Hold winch to fly with a load.','Switch it off to reel the load in.'],
  'Hoist:Hoist pawn','Lower:Lower pawn','Winch:Hold winch','Abort:Stop lift'],
 ['05   /   FREIGHT','Cargo handling',['Pack on the ground. Hover the','Trestle within seven cells to lift.'],
  'Freight:Pack freight','CancelPack:Cancel packing','Hook:Hook pod','Release:Lower pod','Unpack:Unload freight'],
 ['06   /   KIT','Equipment',['Rill fits all five aircraft. Shrike and','Kestrel also take cannon and rockets.'],
  'Belt:Rill','Hammer:Rasp','Lance:Borer','Salvo:Thistle','FreightPod:Freight pod']
];
let s='<svg xmlns="http://www.w3.org/2000/svg" width="2160" height="2016" viewBox="0 0 1440 1344" font-family="Avenir Next, Arial"><rect width="100%" height="100%" fill="#24333b"/>';
s+='<path d="M66 103L101 38H121L86 103ZM98 103L133 38H153L118 103Z" fill="#efb868"/>';
s+=t(178,108,93,'LOW SKIES','f2ebd8',800,'font-family="DIN Condensed, Arial Narrow" letter-spacing="2"');
s+=t(1370,66,23,'FLIGHT CONTROLS','e6b570',650,'text-anchor="end" letter-spacing="3"');
s+=t(1370,101,21,'RimWorld    ·    Vehicle Framework','b6c4be',500,'text-anchor="end"');
for(const [i,[num,title,details,...icons]] of rows.entries()){
  let y=145+i*185;
  s+='<path d="M67 '+y+'H1373" stroke="#516169" stroke-width="1.7"/><path d="M67 '+y+'h62" stroke="#ebb962" stroke-width="5"/>';
  s+=t(68,y+39,19,num,'e8b569',600,'letter-spacing="1.8"');
  s+=t(66,y+84,37,title,'f1eadb',700);
  for(const [j,line] of details.entries())s+=t(67,y+121+26*j,19,line,'c1ceca',500);
  icons.forEach((value,k)=>{
    let [id,label]=value.split(':'),d= i===5?'Icons':'UI';
    let svg=fs.readFileSync(path.join(out,'Vectors',d,id+'.svg'),'utf8');
    let x=425+950*(k+.5)/icons.length,w=i===5?120:103;
    s+='<g transform="translate('+(x-w/2)+' '+(y+70-w/2)+')">'+svg.replace('width="128" height="128"','width="'+w+'" height="'+w+'"')+'</g>';
    s+=t(x,y+152,20,label,'f4f0e2',600,'text-anchor="middle"');
  });
}
s+='<path d="M67 1255H1373" stroke="#516169" stroke-width="1.7"/>';
s+=t(67,1305,20,'ROCKETS','e8b569',700,'letter-spacing="1.7"');
s+=t(205,1305,20,'Fire manually. Pack high-explosive shells without CE, or direct-fire 57 mm rockets with CE ammunition enabled.','c1ceca',500);
render(s+'</svg>','Flight-controls');
