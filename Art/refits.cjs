// Hardware illustrations for VF upgrade nodes, in the same palette as commands.
'use strict';
const {p,s,l,r,e,circle,layer,group,draw,sheet}=require('./symbols.cjs');
const metal='#a1a1a1',shine='#dedede',side='#626262',rim='#353535',black='#141414',
      amber='#d3a046',tan='#ae9066',light='#ecd29b',glass='#35424e',blue='#6ac2da';
const icon=(key,fn)=>draw('Refits',key,fn,3.55);
icon('Rack',()=>{
  r(11,28,106,65,side,true,5);
  r(17,34,94,50,tan,false,2);r(17,34,94,6,light);
  for(const x of [29,83]){
    r(x,24,16,75,metal,true,2);r(x,26,4,70,shine);
    r(x-1,50,18,16,rim,false,1);r(x+3,54,10,8,amber);
  }
  r(53,45,22,12,light,false,1);l('M53 68H75M53 75H68',3,'#574832');
  layer();r(8,89,112,12,metal,true,2);r(10,89,108,4,shine);
  for(const x of [19,90])r(x,100,18,8,side,true,1);
});
icon('Tank',()=>{
  r(29,23,21,16,side,true,3);r(27,18,25,11,metal,true,2);
  l('M60 36V19H81L98 37',6,metal,true);
  layer();r(16,34,96,72,side,true,12);r(17,34,93,61,'#926d33',false,11);
  r(20,37,89,48,amber,false,9);l('M26 44H100',5,light);
  for(const x of [31,85]){
    r(x,32,12,76,metal,true,2);r(x,34,4,71,shine);r(x,86,12,14,rim);r(x+3,89,6,5,metal);
  }
  s('M64 51Q76 68 76 74A12 12 0 0 1 52 74Q52 68 64 51Z',rim);
  l('M59 71Q56 77 63 79',3,shine);
});
icon('Drum',()=>{
  r(16,24,86,49,rim,true,5);
  for(let i=0;i<8;i++){let x=29+i*8;l('M'+x+' 30l-5 37',5,metal);l('M'+(x-1)+' 36l-1 8',4,shine)}
  for(const x of [12,90]){
    r(x,16,16,66,metal,true,3);r(x+1,19,4,57,shine);r(x,62,16,16,side);
  }
  l('M57 71V89',6,metal,true);layer();
  l('M58 88Q46 89 47 99A15 14 0 0 0 77 100V95',8,amber,true);r(45,76,25,15,amber,true,4);r(49,78,17,4,light);
  circle(103,46,13,side,true);circle(103,46,6,shine);
});
icon('Crane',()=>{
  l('M64 12V34M58 36L24 75M70 36L104 75',7,metal,true);
  circle(64,31,13,amber,true);circle(64,31,6,rim);layer();
  r(13,73,102,34,side,true,3);r(15,76,98,22,metal);
  for(let x=23;x<110;x+=14)r(x,77,6,26,rim);
  r(9,65,110,12,amber,true,2);r(10,66,108,4,light);
  for(const x of [15,98])r(x,93,15,17,amber,true,2);
});
icon('Sight',()=>{
  r(22,76,84,29,side,true,6);r(29,84,70,13,rim);
  s('M17 33L33 18H86L110 42V77L96 88H26L17 78Z',metal);
  p('M17 33L33 18H86L96 28H37L27 37Z',shine);r(24,43,23,29,rim,false,3);
  r(30,48,10,11,amber);l('M29 79H40',5,side);layer();
  circle(78,57,35,side,true);circle(78,57,28,glass,true);
  p('M56 46Q66 29 85 34L56 61Z','#526778');
  l('M78 32V48M78 66V82M53 57H69M87 57H103',4,blue);circle(78,57,4,'#f8e6b2');
});
icon('Drive',()=>{
  function gear(x,y,scale,phase){
    group('translate('+x+' '+y+') scale('+scale+') rotate('+phase+')',()=>{
      for(let i=0;i<8;i++){
        const a=i*Math.PI/4,b=a+Math.PI/2;
        const xy=(u,v)=>[u*Math.cos(a)+v*Math.cos(b),u*Math.sin(a)+v*Math.sin(b)].join(' ');
        s('M'+xy(27,-10)+'L'+xy(42,-7)+'L'+xy(42,7)+'L'+xy(27,10)+'Z',metal);
      }
      circle(0,0,33,metal,true);circle(0,0,24,rim);
      circle(0,0,17,amber);circle(0,0,8,black);p('M-16 -5Q-10 -21 8 -14L5 -10L-12 -1Z',light);
    })
  }
  gear(81,48,.94,6);gear(43,83,.81,26);
});
sheet('Refits',6);
