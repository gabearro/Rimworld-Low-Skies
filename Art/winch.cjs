/* Each SVG has a single silhouette behind the material faces. The seated
   pawn and the patient are live atlas frames, sandwiched between layers. */
'use strict';
const {writeSVG}=require('./draw.cjs');
const ink='#070808',iron='#767674',light='#b1b1aa',dark='#444541',cloth='#ae8252',
      edge='#d4a669',leather='#725237',linen='#ded6c0',medical='#24758c';
const pigment={
  steel:['#696966','#aaa9a1','#777573'], cable:['#686b68','#c1bfb5','#828481'],
  khaki:['#956e47','#be986a','#a47a51'], canvas:['#515744','#71745b','#5a5d48']
};
function sprite(name,w,h,body,scale=2){
 const defs=Object.entries(pigment).filter(([id])=>body.includes('url(#'+id+')')).map(([id,c])=>
  '<linearGradient id="'+id+'">'+c.map((v,i)=>'<stop offset="'+i/2+'" stop-color="'+v+'"/>').join('')+'</linearGradient>').join('\n');
 writeSVG('Rig',name,'<svg xmlns="http://www.w3.org/2000/svg" width="'+w*scale+'" height="'+h*scale+'" viewBox="0 0 '+w+' '+h+'" stroke-linecap="round" stroke-linejoin="round">\n<title>Low Skies • '+name+'</title>\n'+(defs?'<defs>'+defs+'</defs>\n':'')+body+'\n</svg>\n');
}
const tag=(name,a,c,pen,n=0)=>'<'+name+' '+a+' fill="'+c+'"'+(n?' stroke="'+pen+'" stroke-width="'+n+'"':'')+'/>';
const box=(x,y,w,h,r,c)=>tag('rect','x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'"',c);
const disc=(x,y,r,c)=>tag('circle','cx="'+x+'" cy="'+y+'" r="'+r+'"',c);
const path=(d,c)=>tag('path','d="'+d+'"',c);
const line=(d,c,n)=>tag('path','d="'+d+'"','none',c,n);
const group=(key,parts)=>'<g id="'+key+'">'+parts+'</g>\n';
const pair=(w,part)=>part+'<g transform="translate('+w+',0) scale(-1,1)">'+part+'</g>';
const keeper=(x,y)=>box(x-8,y-7,16,14,2,dark)+box(x-7,y-6,14,9,1,light)+box(x-4,y-4,8,5,1,leather)+box(x-1.6,y-5,3.2,8,1,'#cac9be');

// Drum, brake housing and wound line. The pivot stays fixed to the door
// rail. Only the fairlead at the end of the extending boom moves outward.
sprite('Winch',128,92,
 group('silhouette',path('M5 26L15 10H38L44 17H85L90 10H109L123 25V69L112 81H89L84 76H40L35 81H16L5 68Z',ink))+
 group('wound-line',box(29,22,69,49,6,'#42443f')+box(29,28,69,34,4,'#898a83')+
  [39,51,63,75,87].map(x=>line('M'+x+' 27v33',light,6)).join(''))+
 group('cheeks',pair(128,path('M11 28L19 16H33L37 22V68L32 75H19L11 65Z',iron)+
  path('M11 28L19 16H33L37 22H23L17 32V62L11 60Z',light)+box(14,32,20,19,3,dark)+box(19,35,10,10,2,cloth)))+
 group('base',box(23,61,82,10,2,dark)+box(38,61,52,5,1,iron)));
sprite('Roller',64,64,
 group('silhouette',disc(32,32,29,ink))+
 group('pulley',disc(32,32,23,'url(#steel)')+disc(32,32,16,dark)+disc(32,32,9,cloth)+disc(31,30,4,'#d7c6a9')));
sprite('Block',56,70,
 group('silhouette',path('M6 17L17 4H39L50 17V41L37 51V56H46V66H10V56H19V51L6 41Z',ink))+
 group('bail',box(24,40,8,20,1,iron)+box(14,57,28,5,1,light))+
 group('cheek',path('M11 19L19 9H37L45 19V38L35 46H21L11 38Z','url(#steel)')+
  box(11,30,34,9,1,cloth)+disc(28,21,9,dark)+disc(28,20,4,light)));

// Each quarter is a continuous strip with transparent side gutters. SVG
// space runs top to bottom. Adjacent tiles share the same phase at the ends.
const height=2048;
const twists=(x,step,c,w)=>Array.from({length:height/step+1},(_,i)=>
 path('M'+(x-15)+' '+(i*step-9)+'l30 18v'+w+'l-30 -18Z',c)).join('');
const strip=(x,c)=>box(x-24,0,48,height,0,ink)+box(x-15,0,30,height,0,c);
sprite('Lines',256,height,
 group('steel-cable',strip(32,'url(#cable)')+twists(32,32,'#696b69',6))+
 group('fast-rope',strip(96,'#bb9666')+box(81,0,6,height,0,'#946d49')+
  twists(96,32,'#795738',9)+twists(96,32,'#e1c192',4))+
 group('webbing',strip(160,'#b88952')+box(145,0,6,height,0,edge)+box(170,0,5,height,0,leather))+
 group('boom',strip(224,'url(#steel)')+box(209,0,6,height,0,light)+box(234,0,5,height,0,dark)+
  box(208,43,32,24,1,dark)+box(208,48,32,13,1,iron)+box(208,201,32,18,1,dark)),1);

// The shoulder leads meet metal eyes outside the pawn's head. The V closes
// at a wide hip belt. Keep the middle above it empty for the pawn's outfit.
sprite('SlingSeat',100,140,
 group('silhouette',path('M10 72Q50 56 90 72L89 110Q86 133 50 134Q14 133 11 110Z',ink))+
 group('seat',path('M16 76Q50 63 84 76L82 108Q80 127 50 128Q20 127 18 108Z','url(#canvas)')+
  pair(100,line('M17 76L20 107Q21 118 36 120',cloth,9))+box(25,114,50,9,3,'url(#steel)')));
sprite('Harness',100,140,
 group('silhouette',pair(100,line('M17 75L28 73L48 103',ink,15)+disc(17,75,9,ink))+
  path('M11 92Q50 98 89 92L86 110Q50 121 14 110Z',ink))+
 group('shoulders',pair(100,line('M17 75L28 73L48 103',edge,8)+disc(17,75,5.5,iron)+disc(16,74,3,light)))+
 group('waist',path('M16 96Q50 102 84 96L82 107Q50 115 18 107Z','url(#khaki)')+
  pair(100,box(24,98,6,11,1,leather))+keeper(50,105)));
sprite('Spreader',110,34,
 group('silhouette',box(3,10,104,17,5,ink)+disc(55,11,9,ink)+pair(110,box(4,11,17,20,5,ink)))+
 group('beam',disc(55,11,5,light)+box(7,14,96,9,2,iron)+box(7,14,96,4,2,light)+box(33,14,44,9,1,cloth)+
  pair(110,box(8,15,9,12,2,dark)+disc(12,21,3,light))));

// The patient's head rests on the raised pad at the right. The medical
// marker is sewn into the foot end, away from hair, helmets and straps.
sprite('Litter',208,102,
 group('silhouette',path('M2 28L16 9Q22 2 38 2H170Q186 2 192 9L206 28V74L192 93Q186 100 170 100H38Q22 100 16 93L2 74Z',ink))+
 group('runners',path('M10 31L24 13H184L198 31V71L184 90H24L10 71Z',iron)+
  path('M10 31L24 10H184L198 31V48L179 22H29L10 48Z',light)+
  path('M15 33L29 16H179L193 33V69L179 86H29L15 69Z',dark))+
 group('canvas',path('M20 33L31 21H177L188 33V65L177 79H31L20 65Z','url(#khaki)')+
  path('M20 58Q104 76 188 58V65L177 79H31L20 65Z','#886343'))+
 group('head-rest',box(127,23,55,52,13,'#978b72')+box(127,22,55,46,12,linen))+
 group('handles',pair(208,box(10,36,9,29,2,'#373b35')+box(22,9,23,10,2,leather)+box(22,83,23,9,2,leather))));
sprite('LitterBelts',208,102,
 group('silhouette',[62,106].map(x=>box(x-9,9,18,80,3,ink)).join('')+
  pair(208,disc(19,15,8,ink)+disc(19,87,8,ink)))+
 group('restraints',[62,106].map(x=>box(x-5,13,10,72,1,'#b1824e')+box(x-5,13,3,72,1,edge)+
  keeper(x,56)+box(x-6,10,12,7,1,light)+box(x-6,82,12,7,1,iron)).join(''))+
 group('eyes',pair(208,disc(19,15,4,light)+disc(19,87,4,light)))+
 group('medical-flap',path('M24 36Q38 33 52 36V65Q38 72 24 65Z','#896a4d')+
  path('M24 33Q38 30 52 33V62Q38 69 24 62Z',linen)+path('M34 38H42V44H48V52H42V58H34V52H28V44H34Z',medical)));
// Soft contact patch, faded as the weight comes off the ground.
sprite('Shadow',160,96,'<defs><radialGradient id="shade"><stop stop-opacity=".83"/><stop offset=".46" stop-opacity=".69"/><stop offset=".76" stop-opacity=".35"/><stop offset="1" stop-opacity="0"/></radialGradient></defs><rect x="3" y="3" width="154" height="90" rx="31" fill="url(#shade)"/>');
