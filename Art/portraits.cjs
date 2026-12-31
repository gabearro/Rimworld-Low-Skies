/*
 * Unmounted equipment. The game reads these side elevations as the ground,
 * recipe and cargo images. The separate in-flight drawings face along +X.
 */
'use strict';
const {p,s,l,r,e,circle,layer,group,draw,sheet}=require('./symbols.cjs');
const icon=(name,fn)=>draw('Icons',name,fn,2.95);
const dk='#262626',shade='#454545',iron='#666666',hi='#989898',
      brass='#b7934e',link='#574735',belt='#8d6a35',slot='#161616';
function rail(x,y,n,step=5){
  for(let i=0;i<n;++i)r(x+i*step,y,2.6,4.7,slot);
}
function feed(x,y,n,w=12){
  for(let i=0;i<n;i++){
    let yy=y+i*5;r(x,yy,w,4.6,i%2?belt:brass);r(x+1,yy+1,w-2,1.3,'#d7b669');
    r(x,yy+3,w,2,link);
  }
  r(x+1,y,2,n*5,link);r(x+w-4,y,2,n*5,link);
}
icon('Belt',()=>{
  // The Rill carries a small sloping box and an exposed belt.
  s('M9 49H16V55H27L31 50H67L71 55H82V59H108L112 55H120V65H83V67H66L62 73H36L28 67H16V78H9Z',dk);
  p('M11 52H15V64L11 70ZM17 57H27V61H17Z',iron);
  s('M32 65H57L62 83H37Z',shade);p('M38 68H54L57 80H42Z',iron);
  r(65,55,18,11,shade);rail(67,58,3);
  r(84,59,25,2.6,iron);r(112,57,6,3,iron);
  p('M31 51H65V65H52V68H29V56Z',iron);
  r(32,52,29,3,hi);r(45,58,14,4,dk);r(32,64,14,17,slot);feed(33,65,3,12);
});
icon('Hammer',()=>{
  // The Rasp has a stepped shroud, a hanging cradle and a broad muzzle brake.
  s('M8 46H14L18 55H27L31 47H60L68 53H88V57H104V51H120V68H104V64H88V68H66L61 72H51V82H61V87H29V82H39V72H26V65H17L14 76H8Z',dk);
  p('M9 49H12L14 56V64L10 69ZM18 57H27V61H18Z',iron);
  r(88,57,17,3,iron);r(104,52,15,12,shade);r(106,52,12,3,hi);
  rail(107,58,2,6);r(65,54,23,11,iron);r(66,54,21,3,hi);
  rail(68,59,4,5);r(44,72,5,11,iron);r(32,82,28,2,iron);
  p('M27 58L32 48H59L65 54V66H27Z',iron);
  r(33,50,24,3,hi);r(44,56,17,7,dk);r(43,58,10,3,hi);
  r(29,60,10,8,shade);circle(45,69,6,dk);circle(45,69,3.8,iron);
});
icon('Lance',()=>{
  // The Borer pairs a short recoil housing with a large, round feed drum.
  s('M8 51H19L24 42H54L60 50H72V55H100V51H119V70H100V66H73V74H57L50 81H17V73H8Z',dk);
  r(69,55,33,5,iron);r(69,56,30,2,hi);r(101,52,18,13,iron);
  r(102,52,15,3,hi);r(114,52,4,17,dk);
  p('M23 45H51L57 54H20Z',iron);r(25,45,24,3,hi);
  r(9,53,60,19,iron);p('M11 53H65L70 57H11Z',hi);r(12,65,50,6,shade);
  r(51,58,14,6,dk);r(10,59,8,8,dk);
  layer();circle(33,72,17,shade,true);circle(33,72,12,iron);
  p('M21 71A12 12 0 0 1 43 65L36 62L27 64Z',hi);
  circle(33,72,5,dk);circle(33,72,2.4,hi);
});
icon('Salvo',()=>{
  // The Thistle has three dark tube mouths and an olive armored casing.
  s('M8 54L14 47H41V40H66L71 47H98L115 54L121 67L115 81L98 85H16L8 78Z',dk);
  r(45,42,19,7,iron);r(16,49,82,33,'#62634e');
  p('M16 49H97L92 55H16Z','#888972');r(16,72,82,10,'#444537');
  r(17,63,76,3,'#393a2d');
  for(let x of [22,73]){
    r(x,47,10,37,dk);r(x+1,47,7,32,iron);r(x+1,49,7,5,hi);
  }
  r(43,59,18,12,shade);r(45,60,14,3,hi);r(46,66,7,3,dk);
  s('M94 51Q105 41 114 54L120 67Q123 77 110 83H95Q81 80 85 67Z',iron);
  p('M94 54Q104 43 114 57L104 52L97 55L88 71Z',hi);
  for(const [x,y] of [[103,59],[94,73],[111,73]]){e(x,y,6,7,dk);e(x,y-1,4,5,slot)}
});
sheet('Weapons',4);
// The full-size thing has an overhanging roof and a 3 by 4 footprint.
// A separate portrait keeps those margins out of the Architect icon.
icon('FreightPod',()=>{
  s('M8 40L30 20H120V86L98 105H8Z','#554f43');
  p('M9 40L30 20H120L98 40Z','#b6ad98');
  for(let n=0;n<7;n++){
    let x=14+n*12;p('M'+x+' 37l16 -14h5l-16 14Z','#948972');
  }
  p('M98 40L120 20V86L98 105Z','#5d5648');
  p('M103 44L116 31V83L103 96Z','#746954');
  r(9,40,89,65,'#92846b');r(10,41,87,6,'#a99d85');
  r(10,97,87,6,'#5d574a');
  for(let n=0;n<7;n++){
    let x=14+11*n;r(x,48,7,48,'#6f6552');r(x+6,47,3,49,'#ab9e85');
  }
  for(let x of [9,89]){
    r(x,39,9,65,dk);r(x+1.5,40,6,63,iron);r(x,39,9,9,hi);
    r(x,68,9,11,dk);r(x+2,71,5,4,hi);
  }
  p('M101 42L119 25V32L101 49Z',shade);
  r(46,57,20,13,'#595549');r(49,60,14,6,'#c1bba7');
});
