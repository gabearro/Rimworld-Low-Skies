/*
 * All five models share these coordinates, in 1/400 of a hull length.
 * X points to the nose, Y to starboard, Z up from the landing surface.
 * Parameters define solid cross sections. Windows, insignia and access
 * panels are patches on those surfaces, never free-floating polygons.
 */
'use strict';
const add=(a,b)=>a.map((v,i)=>v+b[i]), sub=(a,b)=>a.map((v,i)=>v-b[i]), mul=(a,s)=>a.map(x=>s*x);
const norm=a=>mul(a,1/(Math.hypot(...a)||1)),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const mix=(a,b,t)=>a+(b-a)*t, pi=Math.PI;
const vpow=(n,p)=>Math.sign(n)*Math.pow(Math.abs(n),p);
function frame(axis,a,u,v){return axis==='x'?[a,u,v]:axis==='y'?[u,a,v]:[u,v,a]}
function sampler(rows,smooth){
 const deriv=rows.map((r,i)=>{
  let w=rows[i-1],e=rows[i+1];
  return r.map((v,k)=>{
   const d=w?(v-w[k])/(r[0]-w[0]):0,f=e?(e[k]-v)/(e[0]-r[0]):0;
   return !w?f:!e?d:d*f<=0?0:2*d*f/(d+f);
  });
 });
 return a=>{
   let i=0;
   while(i<rows.length-2&&rows[i+1][0]<a)i++;
   let w=rows[i],e=rows[i+1],h=e[0]-w[0],t=Math.max(0,Math.min(1,(a-w[0])/h));
   return smooth?w.map((v,k)=>v+(e[k]-v)*t*t*(3-2*t)+h*t*(1-t)*((1-t)*deriv[i][k]-t*deriv[i+1][k])):
        w.map((v,k)=>mix(v,e[k],t));
 };
}
class Scene{
 constructor(f){this.f=f;this.nodes=[];this.points={};this.joints=[];this.prefix='';}
 group(name,fn){let old=this.prefix;this.prefix+=name+'-';fn();this.prefix=old;}
 point(name,x,y,z){this.points[name]=[x,y,z];}
 grid(name,material,fn,n,m,bias=0,axis='x'){
    let v=[],faces=[];
    for(let i=0;i<=n;i++)for(let j=0;j<=m;j++){
        v.push(fn(i/n,j/m));
        if(i<n&&j<m){
           const a=i*(m+1)+j,b=a+(m+1);
           faces.push(a,b,b+1,a,b+1,a+1);
        }
    }
    const node={name:this.prefix+name,material,vertices:v,faces,bias,axis};
    this.nodes.push(node);return node;
 }
 // Each cross section is [position, horizontal center, vertical center, half width, half height].
 // A smaller exponent gives a round-cornered rectangular section.
 loft(name,material,axis,rows,power=1,smooth=true){
   const section=sampler(rows,smooth);
   const surf=(a,theta,lift=0)=>{
     let [,u,v,w,h]=section(a);
     let t=theta*pi/180;
     return frame(axis,a,u+vpow(Math.sin(t),power)*(w+lift),v+vpow(Math.cos(t),power)*(h+lift));
   };
   const end=rows.length-1, steps=smooth?7:1;
   let node=this.grid(name,material,(i,j)=>{
     let k=Math.min(end-1,Math.floor(i*end+1e-8)),a=mix(rows[k][0],rows[k+1][0],i*end-k);
     return surf(a,j*360);
   },end*steps,48,0,axis);
   for(const k of [0,end]){
      let a=rows[k][0],z=node.vertices.length;node.vertices.push(frame(axis,a,rows[k][1],rows[k][2]));
      for(let j=0;j<48;j++)node.faces.push(z,k*steps*49+j,k*steps*49+j+1);
   }
   const patch=(label,mat,x0,x1,theta0,theta1,taperA=0,taperB=0,lift=.25,round=0)=>{
      let n=Math.max(3,Math.ceil(Math.abs(x1-x0)/3)),m=Math.max(4,Math.ceil(Math.abs(theta1-theta0)/3));
      this.grid(name+'-'+label,mat,(i,j)=>{
          let cut=0;
          if(round>0){
            let h=Math.abs(j*2-1);
            if(h>.65)cut=round*(1-Math.sqrt(Math.max(0,1-((h-.65)/.35)**2)));
          }
          return surf(mix(x0+taperA*j+cut,x1+taperB*j-cut,i),mix(theta0,theta1,j),lift);
      },n,m,lift*.8,axis);
   };
   return {patch,surf,node,section};
 }
 rod(name,mat,a,b,r,r2=r,sides=16,axis){
   let dir=norm(sub(b,a)),u=norm(cross(Math.abs(dir[2])>.94?[0,1,0]:[0,0,1],dir)),v=cross(dir,u);
   if(!axis)axis=Math.abs(dir[0])>.71?'x':Math.abs(dir[1])>.71?'y':'z';
   return this.grid(name,mat,(i,j)=>{
      const t=i<=.25?0:i>=.75?1:.5,rad=i===0||i===1?0:mix(r,r2,t);
      return add(add(a,mul(sub(b,a),t)),add(mul(u,Math.cos(2*pi*j)*rad),mul(v,Math.sin(2*pi*j)*rad)));
   },4,sides,0,axis);
 }
 block(name,mat,[x,y,z],[dx,dy,dz],radius=1.5){
    const w=dy/2,h=dz/2,a=x-dx/2,b=x+dx/2,c=Math.min(w*.96,h*.96,dx*.42,radius);
    return this.loft(name,mat,'x',[[a,y,z,w-c,h-c],[a+c*.33,y,z,w-.25*c,h-.25*c],[a+c,y,z,w,h],
        [b-c,y,z,w,h],[b-c*.33,y,z,w-c*.25,h-c*.25],[b,y,z,w-c,h-c]],.25,false);
 }
 spindle(name,mat,axis,[x,y,z],[a,b,c],power=1){
    let u=axis==='x'?y:x,v=axis==='z'?y:z,t=axis==='x'?x:axis==='y'?y:z;
    return this.loft(name,mat,axis,Array.from({length:11},(_,i)=>{
      let angle=(i-5)*pi/10;
      return [t+a*Math.sin(angle),u,v,b*Math.cos(angle),c*Math.cos(angle)];
    }),power);
 }
 ring(name,mat,[x,y,z],r,thickness,depth){
    return this.grid(name,mat,(i,j)=>{
      let s=r+thickness*Math.cos(i*2*pi);
      return [x+s*Math.cos(j*2*pi),y+depth*Math.sin(i*2*pi),z+s*Math.sin(j*2*pi)];
    },24,64,0,'y');
 }
}
module.exports={Scene,add,sub,mul,norm,cross,mix};
