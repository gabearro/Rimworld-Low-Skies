/*
 * Local-flight commands. 128 px source, designed around the 50 px map gizmo.
 * Cyan gives direction, tan is a pawn, red designates or cancels an order.
 * Leave open space at top right on toggles for the game's own check and X.
 */
'use strict';
const {p,s,l,r,e,circle,layer,group,draw,sheet}=require('./symbols.cjs');
const blue='#51c6e8',warm='#afa58f',crew='#ffedca',gold='#c9972e',
      white='#e3e3e3',silver='#a4a4a4',steel='#696969',dark='#343434',glass='#35424e',
      signal='#ef150d',red='#ae1c1b',yellow='#ffefa9',orange='#f4ce79';
const icon=(key,fn)=>draw('UI',key,fn);
function arrow(x,y,angle,scale=1,c=blue){
  group('translate('+x+' '+y+') rotate('+angle+') scale('+scale+')',()=>{
    s('M0 -31L27 -4H12V30H-12V-4H-27Z',c);
  });
}
function cross(x,y,sz=1){
  group('translate('+x+' '+y+') scale('+sz+')',()=>{
    s('M-34 -21L-21 -34L0 -13L21 -34L34 -21L13 0L34 21L21 34L0 13L-21 34L-34 21L-13 0Z',red);
  });
}
function miniature(x,y,scale,tilt=0){
  group('translate('+x+' '+y+') rotate('+tilt+') scale('+scale+')',()=>{
    // A compact utility helicopter in broadside, with runners and a raised tail.
    l('M-2 12l-3 13M25 14l4 11M-15 26H37l6-3',5,steel,true);
    r(3,-23,8,18,dark,true);r(-29,-26,74,5,steel,true,1);
    s('M-57 -21L-47 -20L-38 -7L-17 -5L-9 -14H19Q32 -14 40 -7L52 3Q58 11 47 16Q40 20 24 20H-2Q-13 20 -19 7L-47 1L-53 5L-56 -1L-50 -7Z',white);
    p('M-54 -17L-48 -17L-40 -5L-16 -2L-10 -10H16L22 -8L16 0H-15L-45 -3Z',silver);
    p('M-15 7Q4 14 29 13Q44 13 52 9Q51 17 30 18H0Q-10 18 -15 7Z','#bababa');
    p('M20 -11Q32 -11 38 -5L50 5H30L21 2Z',glass);
    p('M3 -8H15V2H3Z',glass);
    circle(-46,-5,5,dark);
  });
}
icon('Takeoff',()=>{miniature(64,88,.98);arrow(70,32,0,.81)});
icon('Move',()=>{miniature(62,84,.87,-15);arrow(88,33,45,.96)});
icon('Hover',()=>{
  miniature(64,86,.97);
  r(44,11,15,37,warm,true,1);r(71,11,15,37,warm,true,1);
});
icon('Orbit',()=>{
  group('translate(2 5) scale(.94)',()=>s('M103 89A47 47 0 1 1 85 22L76 30L113 38L108 4L98 12A59 59 0 1 0 114 95Z',warm));
  miniature(65,65,.61);
});
icon('Land',()=>{miniature(64,39,.98);arrow(70,94,180,.82)});
icon('Depart',()=>{
  // The planet distinguishes world travel from the local Fly to arrow.
  circle(52,76,42,'#517798',true);
  p('M17 56Q24 38 50 35L59 48L52 58L36 61L32 75L45 80L55 91L43 110L35 98L29 78L15 69Z','#a7b493');
  p('M76 45Q96 56 93 83L84 94L73 84L70 70L56 65L62 55Z','#a7b493');
  p('M11 70Q17 104 56 103Q79 103 91 89Q83 117 52 118Q12 115 11 70Z','#1b2c3b66');
  layer();miniature(52,79,.71,-10);
  arrow(91,35,45,1.08);
});
function wrench(x,y,sz,rot){
  group('translate('+x+' '+y+') rotate('+rot+') scale('+sz+')',()=>{
    s('M-49 -12Q-44 -25 -28 -25Q-9 -25 -4 -9H39Q51 -9 51 1Q51 11 39 11H-4Q-9 24 -28 24Q-43 24 -49 10H-28L-22 0L-28 -12Z',gold);
    circle(39,1,4,dark);
  });
}
function cannon(){
  s('M12 79L26 67H54L69 80V98H77V107H7V98H13Z',steel);
  p('M10 98H73V105H10Z',dark);p('M18 84L29 73H46L36 85Z',silver);
  layer();
  s('M27 47H60L68 54H93V51H103V67H93V64H68L62 70H52V79H30V71H17V57Z',steel);
  p('M28 52H58L62 57H23Z',silver);
  r(23,64,28,5,dark);circle(41,74,7,dark);circle(41,74,4,silver);
}
icon('Fit',()=>{
  group('translate(2 11) scale(1.09 .95)',cannon);
  wrench(76,43,.86,37);
});
function person(x,y,sc=1){
  group('translate('+x+' '+y+') scale('+sc+')',()=>{
    s('M-10 -32H10V-13H15V34H-15V-13H-10Z',crew);
  });
}
icon('Panel',()=>{
  r(37,20,76,92,'#94826c',true,3);r(43,27,64,78,white);
  r(58,12,35,20,steel,true,3);r(66,10,19,6,steel,true,3);
  layer();
  r(56,44,41,7,steel);r(56,61,41,7,steel);r(56,78,30,7,steel);
  person(26,79,1.04);
});
function door(){
  s('M10 108V39Q10 19 30 19H61Q78 19 78 39V108Z','#cfcfcf');
  p('M19 98V42Q19 29 31 29H56Q68 29 68 42V98Z',glass);
  layer();person(40,70,.83);
  s('M45 73L65 67H96V75H75V83H66L63 76L47 82Z',steel);
  r(55,68,16,3,silver);
}
function aim(x,y){
  group('translate('+x+' '+y+')',()=>{
    circle(0,0,6,signal,true);
    for(let i=0;i<4;i++)group('rotate('+(i*90)+')',()=>r(-4,-29,8,16,signal,true,.6));
  });
}
function flash(x,y){
  group('translate('+x+' '+y+')',()=>{
    p('M-5 0Q0 -17 22 -28L16 -17Q21 -19 26 -20Q19 0 26 19Q20 18 16 15L22 28Q0 17 -5 0Z',yellow);
    p('M0 0Q3 -9 14 -14Q8 0 14 14Q3 10 0 0Z',orange);
  });
}
icon('Mount',()=>{group('translate(2 7) scale(.93 .98)',cannon);aim(90,38)});
icon('Doors',()=>{door();aim(90,38)});
icon('AutoMount',()=>{group('translate(2 12) scale(.95 .94)',cannon);flash(97,68)});
icon('AutoDoors',()=>{door();flash(96,71)});
for(const open of [true,false]){
  icon(open?'Open':'Seal',()=>{
    r(22,17,84,93,steel,true,10);r(30,25,68,76,dark,false,5);
    r(36,30,56,70,'#111111',false,2);
    if(open){
      circle(64,49,13,crew);r(50,65,28,30,crew,false,8);
      r(29,25,13,72,silver,false,2);r(86,25,13,72,silver,false,2);
    }else{
      r(29,25,32,72,silver,false,2);r(67,25,32,72,silver,false,2);
      r(34,31,22,23,glass,false,3);r(72,31,22,23,glass,false,3);
    }
    r(22,97,84,12,white,true,2);layer();
    arrow(open?26:35,75,open?-90:90,.65,open?blue:warm);
    arrow(open?102:93,75,open?90:-90,.65,open?blue:warm);
  });
}
icon('Rocket',()=>{
  group('translate(63 65) rotate(-45)',()=>{
    p('M-36 -9Q-53 -18 -72 0Q-56 14 -36 10Z',orange);
    p('M-39 -6L-63 0L-39 6Z',yellow);
    s('M-41 -18H-30L-11 -10H31Q49 -9 66 0Q49 9 31 10H-11L-30 18H-41L-37 8H-43V-8H-37Z',steel);
    p('M-25 -9H6V9H-25Z',silver);r(-16,-9,6,18,dark);
    p('M6 -10H30Q49 -9 66 0Q49 9 30 10H6Z','#747555');
    r(9,-10,7,20,'#dbad43');p('M20 -9L41 -7L52 -3H20Z','#959676');
    p('M-37 -7H-25V7H-37Z',dark);
  });
});
icon('Cease',()=>{
  r(8,56,112,16,steel,true);r(56,8,16,112,steel,true);
  circle(64,64,14,steel,true);circle(64,64,7,dark);
  layer();s('M12 97L99 12L115 28L28 114Z',red);
});
function hook(x=64,y=62,scale=1){
  group('translate('+x+' '+y+') scale('+scale+')',()=>{
    l('M0 -53V-28',9,dark,true);
    s('M-8 -22H8V-7Q8 3 -8 12Q-22 20 -14 34Q-8 43 4 41Q20 38 24 15L31 24Q31 50 7 55Q-20 62 -31 39Q-45 13 -15 -3L-8 -8Z',silver);
    p('M-22 14Q-31 34 -15 46Q3 59 24 37Q8 62 -14 51Q-38 39 -22 14Z',steel);
    l('M5 1L23 24',5,steel,true);
    layer();r(-22,-37,44,27,gold,true,3);circle(0,-24,7,dark);
  });
}
icon('Abort',()=>{hook(55,60,.88);cross(75,70,1.15)});
icon('Winch',()=>{
  // Same drum and brake housings as the deployed winch. Leave the top
  // right corner empty for the game's Hold winch check mark.
  l('M42 45V82Q24 96 34 107Q48 118 56 96',9,silver,true);
  r(12,21,62,38,dark,true,6);r(19,26,48,25,'#868781',false,2);
  for(const x of [32,43,54])l('M'+x+' 27V49',5,'#bab9af');
  for(const x of [8,61]){
    r(x,16,16,47,'#777773',true,4);
    r(x,16,16,10,silver,false,3);
    r(x+3,31,10,12,'#bc905c',false,2);
  }
  layer();r(32,61,20,19,'#b38852',true,3);circle(42,70,4,dark);
  layer();r(73,60,15,51,blue,true,2);r(99,60,15,51,blue,true,2);
});
const strap='#c39961';
function harness(){
  // Two visible suspension lines run outside the head to the hip belt.
  // Keep the air gap under the spreader at the smallest gizmo size.
  l('M37 9V21',6,silver,true);
  l('M13 24L10 75L18 95M61 24L64 75L56 95',5,strap,true);
  layer();
  r(9,18,56,10,silver,true,2);r(25,18,24,10,strap);
  layer();person(37,80,1.1);
  hipBelt();
}
function hipBelt(){
  // Over-shoulder webbing, wide waist belt, seat sling and clasp.
  layer();l('M24 70L35 95M50 70L39 95',7,strap,true);
  l('M20 97L27 114H47L54 97',6,'#797858',true);
  layer();
  r(15,90,44,11,strap,true,2);r(30,89,14,13,dark);r(33,92,8,7,white);
}
icon('Hoist',()=>{harness();arrow(96,53,0,.91)});
icon('Lower',()=>{harness();arrow(96,77,180,.91)});
// The descent uses a side rope. Extraction uses the rescue harness.
function squad(extract){
  person(53,45,.85);person(75,54,.74);layer();
  group('translate(2 10) scale(.93)',()=>{
    if(extract){harness();return;}
    l('M11 3V115',9,strap,true);
    for(let y=10;y<116;y+=17)l('M7 '+y+'l8 5',3,'#765537');
    r(9,90,17,9,silver,true,2);
    layer();person(37,80,1.1);hipBelt();
  });
  arrow(101,extract?48:82,extract?0:180,.73);
}
icon('Insert',()=>squad(false));
icon('Extract',()=>squad(true));
function box(){
  s('M9 62L34 47H118V96L94 111H9Z','#5a5144');
  p('M9 62L34 47H118L94 62Z','#b39e80');
  r(9,62,85,49,'#99846a');
  for(let i=0;i<5;i++){
    r(16+15*i,68,9,37,'#75614b');
    r(24+15*i,68,3,37,'#b19b7c');
  }
  p('M94 62L118 47V96L94 111Z','#655746');
  p('M99 66L113 57V93L99 102Z','#887359');
}
icon('Freight',()=>{box();layer();s('M14 23H63Q83 23 83 44V58H99L73 85L47 58H63V47Q63 43 58 43H14Z',blue)});
icon('Hook',()=>{group('translate(1 31) scale(.8)',box); hook(77,47,.70)});
icon('Release',()=>{group('translate(-1 -29) scale(.89)',box); arrow(86,85,180,.97)});
icon('Unpack',()=>{box();layer();
  s('M28 87V44Q28 24 48 24H72V9L101 34L72 59V44H53Q48 44 48 49V87Z',blue);
});
icon('CancelPack',()=>{box();cross(64,57,1.21)});
sheet('Controls',5);
