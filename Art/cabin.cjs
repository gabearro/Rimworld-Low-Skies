/* Doorway rendering in two planes. The shaded cabin sits under the game's
   real pawn atlas. The raised door track and the step cover the seat base. */
'use strict';
const {writeSVG}=require('./draw.cjs');
function cabin(w,series,benches) {
  function save(key,content) {
    const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+(w*2)+'" height="256" viewBox="0 0 '+w+' 128" stroke-linejoin="round" stroke-linecap="round">'+
      '<title>'+series+' cabin '+key+'</title><defs>'+
      '<linearGradient id="inside" x2="0" y2="1"><stop stop-color="#0b0b0b"/><stop offset="1" stop-color="#383838"/></linearGradient>'+
      '<linearGradient id="alloy" x2="0" y2="1"><stop stop-color="#cecece"/><stop offset=".34" stop-color="#999999"/><stop offset="1" stop-color="#5a5a5a"/></linearGradient></defs>'+content+'</svg>';
    writeSVG('Cabin',series+key,svg);
  }
  const beam=(x,y,r,b,colour,round=1)=>'<rect x="'+x+'" y="'+y+'" width="'+r+'" height="'+b+'" rx="'+round+'" fill="'+colour+'"/>';
  const stroke=(d,c,n)=>'<path d="'+d+'" stroke="'+c+'" stroke-width="'+n+'" fill="none"/>';
  const path=(d,c)=>'<path d="'+d+'" fill="'+c+'"/>';
  const mirror=content=>'<g>'+content+'</g><g transform="translate('+w+' 0) scale(-1 1)">'+content+'</g>';
  let back=beam(4,7,w-8,103,'#090909',13)+beam(9,12,w-18,94,'#575757',10)+beam(14,15,w-28,88,'url(#inside)',8);
  for(let i=0;i<benches;i++){
     const x=(i+.5)*(w-24)/benches+12,seat=Math.min(68,w/benches-38);
     back+=beam(x-seat/2,36,seat,57,'#131313',11)+beam(x-seat/2+4,39,seat-8,50,'#353535',8)+
           beam(x-18,33,36,14,'#424242',6)+beam(x-17,49,34,4,'#1b1b1b',2)+
           stroke('M'+(x-seat/2+8)+' 54v27M'+(x+seat/2-8)+' 54v27','#212121',6);
  }
  back+=mirror(path('M10 19L22 27V89L10 101Z','#282828')+beam(14,32,3,44,'#707070',1.5));
  back+=beam(8,92,w-16,14,'#0e0e0e',3)+beam(10,94,w-20,4,'#474747',1);
  back+=beam(1,5,w-2,14,'#090909',6)+beam(5,8,w-10,7,'url(#alloy)',3)+beam(12,9,w-24,2,'#dadada');
  back+=mirror(path('M3 19L20 16L13 28V88L21 99L5 106Z','#0a0a0a')+
    path('M7 21L14 19L10 26V89L15 98H8Z','#858585')+beam(6,46,5,21,'#c7c7c7',2));
  save('Bay',back);
  if(series==='Rescue')return;
  let rail=beam(3,92,w-6,19,'#090909',5)+beam(8,95,w-16,11,'url(#alloy)',2)+beam(10,96,w-20,3,'#e3e3e3');
  rail+=mirror(path('M16 111L22 121H35V109Z','#121212')+path('M21 110L25 117H30V110Z','#646464'));
  rail+=beam(9,115,w-18,11,'#121212',4)+beam(14,117,w-28,4,'#999999',1);
  const mid=w*.5;
  for(let k=-1;k<=1;k++)rail+=path('M'+(mid+k*14-6)+' 106l6 -11h7l-6 11Z','#222222');
  save('Sill',rail);
  let leaf=beam(3,7,w-6,99,'#101010',10)+beam(7,11,w-14,91,'url(#alloy)',7);
  for(let i=0;i<benches;i++){
    let cw=(w-20)/benches,x=cw*i+10;
    leaf+=beam(x+6,21,cw-12,45,'#1a1a1a',7)+beam(x+10,25,cw-20,36,'#303030',5)+beam(x+14,26,cw-28,4,'#484848',2);
  }
  leaf+=beam(8,74,w-16,24,'#696969',3)+beam(w-30,77,18,8,'#202020',3)+beam(w-28,78,14,2,'#cecece',1);
  save('Slide',leaf);
}
cabin(144,'Single',1);cabin(288,'Double',2);
cabin(288,'Rescue',1);
