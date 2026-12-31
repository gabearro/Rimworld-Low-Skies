/* White alpha artwork. RimWorld supplies a separate color and lifetime for
 * each moving particle, so dust, spray and powder can mix along a shore. */
'use strict';
const {writeSVG}=require('./draw.cjs');
function save(id,shapes,size=128){
 const start='<svg xmlns="http://www.w3.org/2000/svg" width="'+size+'" height="'+size+'" viewBox="0 0 128 128">';
 writeSVG('Effects',id,start+'<defs><radialGradient id="turbulence"><stop stop-color="#fff"/><stop offset=".48" stop-color="#fff" stop-opacity=".73"/><stop offset=".82" stop-color="#fff" stop-opacity=".18"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient></defs>'+shapes+'</svg>');
}
const wisp=(x,y,w,h,ang,a)=>'<ellipse rx="'+w+'" ry="'+h+'" opacity="'+a+'" fill="url(#turbulence)" transform="translate('+x+' '+y+') rotate('+ang+')"/>';
let cloud=wisp(63,66,59,39,-7,.45);
for(let pt of [[28,63,23,21,9,.58],[46,47,24,17,5,.5],[65,54,30,27,-16,.62],
  [89,52,22,17,15,.53],[99,68,24,20,-7,.66],[83,80,30,16,-24,.64],
  [54,83,29,19,10,.56],[35,80,19,17,4,.34],[74,36,13,9,23,.25],
  [58,72,32,14,25,.4],[30,99,16,9,0,.19],[102,35,10,8,2,.19]])cloud+=wisp(...pt);
save('Puff',cloud);
save('Debris','<g fill="#fff"><path d="M25 67l7 -18l5 8l-10 14Z M67 91l2 -13l6 1l-1 7Z M88 32l4 -8l9 1l-7 10Z M104 78l6 -11l7 6l-9 10Z M45 109l3 -11l6 3l-5 9Z" /><path opacity=".6" d="M18 37l4 -4l5 4l-3 5Z M63 24l2 -8l4 4l1 5Z M90 99l5 -4l3 6l-6 2Z M49 53l6 -6l5 4l-6 8Z"/></g>',64);
let wave=wisp(65,59,58,14,4,.63)+wisp(52,71,35,17,6,.45);
wave+='<g fill="white"><path d="M9 67Q32 37 96 53L121 72Q88 52 73 57Q45 50 9 67Z"/><path opacity=".55" d="M14 78Q48 53 73 61Q47 64 14 78ZM62 45Q76 40 95 50Z M81 66Q109 73 117 86Z"/></g>';
for(let [x,y,r] of [[22,52,2],[34,47,1.3],[11,61,1.4],[56,41,2.1],[62,38,1.25],[101,54,2.5],[112,61,1.7],[29,68,1]]){
 wave+='<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="white"/>';
}
save('Foam',wave);
