/* Real pawn artwork comes from the game's atlas. These separate, editable
   layers leave room for faces, hair, hats, clothing and a downed pose. */
'use strict';
const {writeSVG}=require('./draw.cjs');
const ink='#151819',iron='url(#alloy)',web='url(#web)',gold='#efac45';
function sprite(id,w,h,body){
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w*2+'" height="'+h*2+'" viewBox="0 0 '+w+' '+h+'" stroke-linecap="round" stroke-linejoin="round"><title>'+id+'</title><defs>'+
 '<linearGradient id="alloy" x2="0" y2="1"><stop stop-color="#e0e0dd"/><stop offset=".25" stop-color="#afb3b1"/><stop offset=".69" stop-color="#666e70"/><stop offset="1" stop-color="#414549"/></linearGradient>'+
 '<linearGradient id="web" x2="0" y2="1"><stop stop-color="#ffce73"/><stop offset=".28" stop-color="#eda447"/><stop offset=".82" stop-color="#cd7329"/><stop offset="1" stop-color="#9f501d"/></linearGradient>'+
 '</defs>'+body+'</svg>';
 writeSVG('Rig',id,svg);
}
const box=(x,y,w,h,r,c,s=0)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'" fill="'+c+'" stroke="'+ink+'" stroke-width="'+s+'"/>';
const disc=(x,y,r,c,s=0)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+c+'" stroke="'+ink+'" stroke-width="'+s+'"/>';
const path=(d,c,w=0)=>'<path d="'+d+'" fill="'+c+'" stroke="'+ink+'" stroke-width="'+w+'"/>';
const stroke=(d,c,w)=>'<path d="'+d+'" fill="none" stroke="'+c+'" stroke-width="'+w+'"/>';
const edged=(d,c,w,n)=>stroke(d,ink,w+n*2)+stroke(d,c,w);
const pair=(width,part)=>part+'<g transform="translate('+width+',0) scale(-1,1)">'+part+'</g>';
const buckle=(x,y,w=14)=>box(x-w/2,y-6,w,12,2,iron,2.4)+box(x-w/2+3,y-2,w-6,5,1,ink)+box(x-1.6,y-3,3.2,6,1,'#e1e2d9');
// Webbing wraps around the seat and hips. Stay below the neck.
sprite('SlingSeat',100,140,
 path('M17 72Q50 60 83 72L84 111Q83 129 50 131Q17 129 16 111Z','#4a5050',4)+
 pair(100,edged('M17 111L14 76L22 69',web,8,2.6)+disc(17,72,5,iron,2.6))+
 box(17,112,66,12,4,iron,2.6)+box(24,113,52,4,1,'#acb8b8'));
sprite('Harness',100,140,
 pair(100,edged('M17 74L28 72L53 105',web,7.6,2.25)+stroke('M29 70L47 94','#ffe4a3',1.8))+
 path('M16 96Q49 103 84 96L82 107Q49 115 18 107Z',web,2.8)+
 pair(100,box(24,98,6,12,1,iron,1.8))+buckle(50,105,19));
// The crossbar takes both straps outboard of the passenger's head.
sprite('Spreader',110,34,
 edged('M53 19L50 9Q55 3 60 9L57 19',iron,4,2.4)+
 box(7,14,96,10,3,iron,3.3)+box(33,16,44,5,1,gold)+
 pair(110,box(7,14,11,15,2,'#61666a',2.4)+disc(12,21,2.4,'#e5e3d3')));
// A rigid rescue litter, padded edges and two independent locking belts.
// Its long axis points right. The occupant's head is at the right end.
sprite('Litter',208,102,
 box(6,7,196,88,26,iron,5)+box(12,12,184,76,21,'#303a3a',3.4)+
 box(18,16,172,67,16,'#7c8073',2.6)+box(19,63,170,19,10,'#606457')+
 box(130,20,56,59,12,'#b1b19d',2.5)+box(135,22,45,6,3,'#d7d4be')+
 pair(208,box(11,28,8,46,3,web,2.2)+box(25,6,25,11,3,web,2.6)+box(25,84,25,11,3,web,2.6))+
 box(19,87,170,6,2,'#494f50',2.5)+box(65,88,78,2,.8,'#929995'));
sprite('LitterBelts',208,102,
 [60,108].map(x=>edged('M'+x+' 16V84',web,9,2.6)+stroke('M'+(x-2)+' 21V77','#ffdb84',1.7)+
   buckle(x,57,14)+box(x-7,10,14,7,1,iron,2)+box(x-7,82,14,7,1,iron,2)).join('')+
 pair(208,disc(30,14,5,iron,2.7)+disc(30,86,5,iron,2.7))+
 box(57,86,94,5,1,'#a4aaa8',1.8));
sprite('Block',56,70,
 path('M11 17L19 6H37L45 17V42L37 53H19L11 42Z',iron,5)+
 box(12,25,32,14,2,web,3.7)+disc(28,19,9,'#3b3f42',3.4)+disc(28,18,4,'#d2d3ce')+
 box(22,46,12,15,2,iron,3.4)+box(14,55,28,9,2,'#b6b9b3',3.4));
sprite('Roller',64,64,disc(32,32,26,iron,6)+disc(32,32,17,'#3b4142',4)+disc(32,32,9,web,3.6)+disc(31,30,3,'#ffecbe'));
// Soft contact patch, faded as the weight comes off the ground.
sprite('Shadow',160,96,'<defs><radialGradient id="shade"><stop stop-opacity=".83"/><stop offset=".46" stop-opacity=".69"/><stop offset=".76" stop-opacity=".35"/><stop offset="1" stop-opacity="0"/></radialGradient></defs><rect x="3" y="3" width="154" height="90" rx="31" fill="url(#shade)"/>');
