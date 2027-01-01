/* Ground scars are independent of every paint mask. Long axis points
   along the velocity vector, with the stop at the upper end of the SVG. */
'use strict';
const {writeSVG}=require('./draw.cjs');
function gouge(stone){
  const tone=stone?['#252420','#343435','#ccc7b5','#54524c']:['#30231b','#523b29','#c69b6b','#704d32'];
  let seed=stone?5724:719;
  function noise(){seed=(seed*48271)%2147483647;return seed/2147483647}
  let layers='';
  function path(d,color,opacity){layers+='<path d="'+d+'" fill="'+color+'" opacity="'+opacity+'"/>\n'}
  function streak(x,y,w,h,opacity,color){
    const points=[];
    for(const side of [-1,1])for(let i=0;i<33;i++){
      const t=side===1?1-i/32:i/32;
      const base=x+Math.sin(7*t)*w*.12+Math.sin(12*t)*w*.06;
      const edge=w*(.40+noise()*.3)*Math.pow(Math.sin(Math.PI*t),.41);
      points.push((base+side*edge).toFixed(1)+' '+(y+t*h).toFixed(1));
    }
    path('M'+points.join('L')+'Z',color,opacity);
  }
  streak(95,4,126,482,stone?.15:.31,tone[0]);
  streak(97,3,80,463,stone?.12:.29,tone[3]);
  for(const [x,side] of [[54,-1],[140,1]]){
    streak(x,8,stone?19:31,491,.46,tone[3]);
    streak(x-side*3,11,stone?7:18,475,.67,tone[0]);
    streak(x+side*10,8,4,456,.45,tone[2]);
    for(let i=0;i<13;i++){
      const y=16+noise()*361;
      streak(x+(noise()-.5)*27,y,1+noise()*4,21+noise()*108,.18+noise()*.41,tone[i%3===0?2:0]);
    }
    for(let i=0;i<(stone?12:65);i++){
      const y=14+noise()*459;
      const size=(1+noise()*5)*(1-y/660);
      const dx=x+side*(4+noise()*36);
      let pt=(a,b)=>(dx+size*a).toFixed(1)+' '+(y+size*b).toFixed(1);
      path('M'+pt(-1,0)+'L'+pt(-.1,-.8)+'L'+pt(.85,-.6)+'L'+pt(.62,.8)+'L'+pt(-.6,.59)+'Z',tone[i%2],.59);
      path('M'+pt(-1,0)+'L'+pt(-.1,-.8)+'L'+pt(.85,-.6)+'L'+pt(.5,-.35)+'L'+pt(-.4,-.23)+'Z',tone[2],.45);
    }
  }
  for(const x of [70,86,103,116])streak(x,19+noise()*63,2+noise()*9,196+noise()*139,.29,tone[0]);
  const start='<svg xmlns="http://www.w3.org/2000/svg" width="192" height="512" viewBox="0 0 192 512">';
  return start+layers+'</svg>\n';
}
for(const stone of [false,true])writeSVG('Effects',stone?'Scrape':'Gouge',gouge(stone));
