/* Separate hardware sprites. Weapon art points east and turns on its trunnion. */
'use strict';
const {begin,grp,p,s,l,rect,oval,circ,vent,finish,writeSVG}=require('./draw.cjs');
const light='d8d8d8',pale='eeeeee',grey='929292',dark='363636',steel='696969',ink='141414';
function gun(name,draw) {
  begin(name,3.8);
  draw();
  writeSVG('Equipment',name,finish(name,'0 0 200 200',256,256));
}
function pivot(x=90,y=101){
  rect(x-19,y-38,38,77,6,'@dark',true);
  rect(x-16,y-34,32,12,2,grey);
  rect(x-16,y+22,32,12,2,steel);
  rect(x-11,y+25,22,6,2,dark);
}
function gear(x,y,count){for(let i=0;i<count;i++){rect(x+7*i,y,4,10,1,light);rect(x+7*i,y+9,4,5,1,steel)}}
gun('Belt',()=>{
  pivot(83,100);
  s('M17 76H31V90H55V110H31V123H17L11 116V84Z','@dark');
  rect(13,86,8,27,3,steel);
  rect(53,100,39,42,3,'@metal',true);gear(60,121,4);
  rect(102,95,84,10,1,'@metal',true);rect(173,92,16,16,2,dark,true);rect(174,94,12,4,0,grey);
  rect(94,90,52,20,3,'@metal',true);vent(111,95,5,6,11,0,ink);
  rect(35,82,74,36,3,'@body',true);rect(43,87,56,25,2,steel);
  rect(48,90,10,22,2,grey);rect(69,91,36,18,3,'@dark');
  rect(72,94,28,5,0,grey);
});
gun('Hammer',()=>{
  pivot(76);
  s('M15 71H25L37 91V109L25 129H15L9 118V82Z','@dark');
  rect(13,81,8,38,4,steel);
  rect(56,46,46,43,6,'@metal',true);gear(62,60,5);
  rect(99,93,76,14,1,'@metal',true);
  rect(165,87,25,26,2,steel,true);vent(170,93,3,6,14,0,ink);
  rect(99,86,40,28,3,'@dark',true);rect(113,88,7,23,1,grey);rect(127,88,6,23,1,steel);
  s('M28 89L41 78H99L110 86V114L99 122H41L28 111Z','@body');
  rect(36,86,64,28,3,'@dark');rect(50,91,18,18,3,grey);rect(78,90,37,8,2,steel);
  circ(54,130,6,dark,true);
});
gun('Lance',()=>{
  pivot(72);
  rect(90,91,88,18,2,'@metal',true);
  rect(153,89,13,22,2,dark,true);
  rect(172,87,20,26,3,'@metal',true);rect(185,88,5,24,1,dark);
  rect(19,66,59,68,8,'@dark',true);
  for (const y of [63,117]){rect(17,y,48,20,4,'@metal',true);rect(22,y+3,8,14,3,light);rect(39,y+4,20,5,1,dark)}
  rect(77,82,56,36,4,'@metal',true);vent(99,88,4,8,22,1,ink);
  s('M11 88L23 79H78L93 88V112L78 121H23L11 112Z','@body');
  rect(27,85,50,30,4,'@metal');rect(18,90,15,20,2,dark);rect(40,90,28,20,2,steel);rect(43,94,22,5,2,light);
});
gun('Salvo',()=>{
  pivot(94,99);
  rect(23,50,143,100,15,'@dark',true);
  for(let i=0;i<3;i++){
    let y=56+32*i;
    rect(19,y,156,25,6,'@metal',true);rect(27,y+2,91,6,2,grey);
    rect(154,y-1,24,27,3,grey,true);oval(177,y+12,9,14,'@dark',true);oval(178,y+12,4,9,ink);
  }
  rect(40,48,16,104,4,'@body',true);rect(122,48,16,104,4,'@body',true);
  rect(66,78,46,44,6,'@metal',true);rect(74,84,30,28,4,'@dark');
  for(let i=0;i<3;i++)rect(79+i*8,90,5,14,1,light);
});
gun('Swivel',()=>{pivot();rect(66,82,58,36,6,'@metal',true);rect(28,92,142,16,3,'@dark',true);rect(50,83,60,34,4,'@body',true);rect(63,92,38,15,2,dark);rect(125,94,60,12,0,steel,true)});
// A stationary mounting shoe between the wing or chin and its weapon.
// The rear fork stays overlapped with the hull as the gun traverses.
gun('Socket',()=>{
  s('M17 76H65L81 69H105L122 86V114L105 131H81L65 124H17Z','@dark');
  rect(23,82,58,36,4,steel);
  rect(24,83,55,7,2,grey);
  rect(28,108,52,10,2,dark);
  circ(99,100,29,'@metal',true);circ(99,100,22,dark,true);circ(99,100,13,grey);
  rect(94,91,9,17,1,steel);
});
const svg=(body,viewBox='0 0 100 100')=>'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="'+viewBox+'" stroke-linecap="round" stroke-linejoin="round">'+body+'</svg>';
writeSVG('Equipment','Hook',svg('<path d="M50 10V42C50 54 27 48 27 68A23 23 0 1 0 73 68" fill="none" stroke="#131313" stroke-width="22"/><path d="M50 10V42C50 54 27 48 27 68A23 23 0 1 0 73 68" fill="none" stroke="#dedede" stroke-width="11"/><rect x="34" y="11" width="32" height="23" rx="4" fill="#aaa" stroke="#111" stroke-width="6"/>'));
writeSVG('Equipment','Contact',svg('<defs><radialGradient id="a"><stop stop-color="#000" stop-opacity=".16"/><stop offset=".68" stop-color="#000" stop-opacity=".064"/><stop offset="1" stop-color="#000" stop-opacity="0"/></radialGradient></defs><circle cx="50" cy="50" r="50" fill="url(#a)"/>'));

// A hot, tapered plume. The nozzle is at the center of the right edge.
writeSVG('Equipment','Exhaust','<svg xmlns="http://www.w3.org/2000/svg" width="192" height="64" viewBox="0 0 192 64">'+
 '<defs><linearGradient id="jet"><stop stop-color="#ea7836" stop-opacity="0"/><stop offset=".43" stop-color="#f99138" stop-opacity=".52"/><stop offset=".85" stop-color="#ffd762" stop-opacity=".95"/><stop offset="1" stop-color="#fff5c3"/></linearGradient>'+
 '<radialGradient id="halo"><stop stop-color="#ffac46" stop-opacity=".85"/><stop offset="1" stop-color="#ff962d" stop-opacity="0"/></radialGradient></defs>'+
 '<ellipse cx="142" cy="32" rx="50" ry="31" fill="url(#halo)"/><path d="M0 32L119 22 102 17 166 24 192 23 192 41 156 40 95 47 108 41Z" fill="url(#jet)"/>'+
 '<path d="M71 32L153 28 138 25 192 27 192 37 151 38 162 35Z" fill="#ffffdc" fill-opacity=".92"/></svg>');

// A very short flash in the aircraft's own draw stack. The hot end is east.
writeSVG('Equipment','Flash','<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">'+
 '<defs><radialGradient id="burn"><stop stop-color="#fffdd5" stop-opacity=".96"/><stop offset=".31" stop-color="#ffbf52" stop-opacity=".79"/>'+
 '<stop offset=".65" stop-color="#ff9f3f" stop-opacity=".3"/><stop offset="1" stop-color="#ffb238" stop-opacity="0"/></radialGradient></defs>'+
 '<circle cx="64" cy="64" r="63" fill="url(#burn)"/>'+
 '<path d="M37 64L54 57 42 39 62 52 78 19 75 55 102 41 82 59 124 64 79 70 106 88 71 75 67 106 59 76 41 86 53 68Z" fill="#ffcc5e"/>'+
 '<path d="M39 64L59 59 55 52 64 57 71 42 70 60 112 64 69 68 67 85 61 69Z" fill="#fffce1"/></svg>');
