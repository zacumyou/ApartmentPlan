import React from 'react';

// Fixed axonometric projection. Only the measured geometry varies over time.
type Pt=[number,number,number?];
const ink='#c1d8e6',asphalt='#374859',chalk='#e2edf4',sand='#788fa1',turf='#21585f',blue='#51f4df',orange='#24998f',teal='#489998';
const sheet=<g>
 <path d={Array.from({length:21},(_,i)=>'M'+(8+i*10)+' 1v140').join('')+Array.from({length:14},(_,i)=>'M0 '+(6+i*10)+'h216').join('')} stroke="#20374a" strokeWidth=".45"/>
 <path d="M6 12V6H12M204 6H210V12M210 130V136H204M12 136H6V130" fill="none" stroke="#668498" strokeWidth=".8"/>
</g>;
const project=([x,y,z=0]:Pt)=>[108+(x-y)*1.025,24+(x+y)*.535-z];
const n=(v:number)=>Math.round(v*10)/10;
const xy=(p:Pt)=>project(p).map(n).join(' ');
const rect=(x:number,y:number,w:number,d:number,z=0):Pt[]=>[[x,y,z],[x+w,y,z],[x+w,y+d,z],[x,y+d,z]];
const arc=(x:number,y:number,r:number,a=0,b=360):Pt[]=>Array.from({length:25},(_,i)=>{const t=(a+(b-a)*i/24)*Math.PI/180;return [x+r*Math.cos(t),y+r*Math.sin(t)]});
export function detailScene(kind:string,v:number,base:number,example:number){
 const shapes:React.ReactNode[]=[];
 const ratio=Math.abs(v)/Math.max(1e-6,Math.abs(base),Math.abs(example));
 const path=(points:Pt[],fill:string,stroke='none',size=.8,dash?:string)=>{
  shapes.push(<path key={shapes.length} d={'M'+points.map(xy).join('L')+(fill==='none'?'':'Z')} fill={fill} stroke={stroke} strokeWidth={size} strokeLinejoin="round" strokeLinecap="round" strokeDasharray={dash}/>);
 };
 const line=(p:Pt[],c:string,w=1,dash?:string)=>path(p,'none',c,w,dash);
 const pad=(x:number,y:number,w:number,d:number,c:string,s='none')=>path(rect(x,y,w,d),c,s);
 const dot=(p:Pt,r:number,c:string,s='none')=>{const [x,y]=project(p);shapes.push(<circle key={shapes.length} cx={x} cy={y} r={r} fill={c} stroke={s} strokeWidth={.8}/>)};
 // Capped dimension line with drafting ticks, in screen space.
 function dimension(a:Pt,b:Pt){
  const [x,y]=project(a),[u,w]=project(b),len=Math.hypot(u-x,w-y);
  const dx=len>.01?(u-x)/len:1,dy=len>.01?(w-y)/len:0;
  const p=(t:number,h:number)=>n(x+dx*t-dy*h)+' '+n(y+dy*t+dx*h);
  let d='M'+p(-3,0)+'L'+p(len+3,0);
  for(const t of len<1?[0]:[0,len])d+='M'+p(t,-5)+'L'+p(t,5)+'M'+p(t-2,-2)+'L'+p(t+2,2);
  shapes.push(<path key={shapes.length} d={d} fill="none" stroke="#071924" strokeWidth="2.8"/>,
   <path key={shapes.length+1} d={d} fill="none" stroke={blue} strokeWidth="1.25"/>);
 }
 function road(points:Pt[],walk=false){
  line(points,walk?'#90a6b5':'#9aafbc',walk?6:17);
  line(points,walk?sand:asphalt,walk?4.5:15.5);
  if(!walk)line(points,chalk,.75,'5 4');
 }
 function tree(x:number,y:number,r=5){
  line([[x,y],[x,y,9]],ink,1);
  dot([x,y,9],r,'#18535b',blue);
  line([[x-r*.56,y,9],[x+r*.56,y,9]],blue,.6);
 }
 function house(x:number,y:number,w=19,d=17,h=15,floors=2,lit=false,angle=0){
  const cs=Math.cos(angle),sn=Math.sin(angle);
  const pt=(a:number,b:number,z=0):Pt=>[x+w/2+(a-w/2)*cs-(b-d/2)*sn,y+d/2+(a-w/2)*sn+(b-d/2)*cs,z];
  path([pt(0,0),pt(w,0),pt(w,d),pt(0,d)],'#142d43','#7396ad',.65);
  const walls:[[number,number],[number,number]][]=[[[0,0],[w,0]],[[w,0],[w,d]],[[w,d],[0,d]],[[0,d],[0,0]]];
  for(const [[a,b],[c,e]] of walls){
   const start=pt(a,b),end=pt(c,e);
   if(project(end)[0]>=project(start)[0])continue;
   path([start,end,pt(c,e,h),pt(a,b,h)],end[1]>start[1]?'rgba(43,81,108,.88)':'rgba(69,112,141,.85)',ink,.75);
   for(let j=1;j<floors;j++){
    const z=j*h/floors;
    line([pt(a,b,z),pt(c,e,z)],lit?blue:'#91b5c9',lit?1.5:.55);
   }
   if(h>12)for(const f of [.25,.5,.75]){
    const i=a+(c-a)*f,k=b+(e-b)*f;
    line([pt(i,k),pt(i,k,h)],'#89acbf',.45);
   }
  }
  path([pt(0,0,h),pt(w,0,h),pt(w,d,h),pt(0,d,h)],'rgba(110,158,186,.85)',chalk,.85);
  if(w>10&&d>10)path([pt(2,2,h),pt(w-2,2,h),pt(w-2,d-2,h),pt(2,d-2,h)],'#507894','#b1cddc',.55);
 }
 function car(x:number,y:number){
  pad(x,y,6,13,'#607b8c',ink);pad(x+.7,y+3,4.6,6,'#263e52',ink);
 }
 const edge=(x:number)=>line([[x,3],[x,97]],blue,1.15,'5 3');
 const row=(y:number)=>road([[3,y],[97,y]]);
 const strip=(x:number)=>road([[x,4],[x,96]]);
 const ring=(x:number,y:number,w:number,d:number,r:number):Pt[]=>[
  ...arc(x+w-r,y+r,r,-90,0),...arc(x+w-r,y+d-r,r,0,90),
  ...arc(x+r,y+d-r,r,90,180),...arc(x+r,y+r,r,180,270),[x+w-r,y]];
 // Flat drawing sheet, no terrain plinth or decorative props.
 switch(kind){
 case 'villaGap':case 'BuildingGap':case 'GapTolerance':{
  const gap=kind==='GapTolerance'?29-v*4:kind==='villaGap'?v*4:36*ratio;
  const w=kind==='villaGap'?25:19,x=50-w-gap/2,right=50+gap/2;
  row(78);
  if(kind==='GapTolerance')pad(35,29,30,36,'#1c515f');
  for(const a of [x,right]){pad(a,34,w,33,'#254359');house(a+2,37,w-4,23,kind==='villaGap'?17:31,kind==='villaGap'?2:4)}
  if(gap<0)pad(right,59,-gap,10,orange);
  if(kind==='GapTolerance')line([[64.5,30],[64.5,69]],chalk,2,'4 3');
  if(gap>0)pad(x+w,34,gap,31,'rgba(57,226,205,.18)');
  dimension([x+w,66],[right,66]);break;
 }
 case 'villaRoadOverlap':case 'villaBoundaryOverflow':case 'villaBoundary':case 'BuildingBoundary':case 'boundaryMargin':case 'WalkBoundary':case 'villaConnectionDistance':case 'BoundaryParallelRange':{
  const overlap=kind==='villaRoadOverlap'||kind==='villaBoundaryOverflow',walk=kind==='WalkBoundary'||kind==='BoundaryParallelRange',detect=kind==='villaConnectionDistance';
  const gap=(overlap?-14:29)*ratio,x=overlap?42:24,a=x+gap;
  if(kind==='villaRoadOverlap')strip(x-7);
  else{pad(0,0,x,100,'#1a3144');edge(x)}
  if(walk){road([[a,5],[a,94]],true);if(kind==='BoundaryParallelRange')line([[x,39],[a,39]],'#32737a',6)}
  else if(detect){strip(a+8);dot([x,80],4,blue,'white');house(73,23);}
  else if(kind==='villaBoundary'){strip(a+7);house(a+17,35);house(a+17,57)}
  else{
   pad(a,22,29,56,'#254359');
   for(const y of [24,49])house(a+2,y,23,21,kind==='BuildingBoundary'?26:16,kind==='BuildingBoundary'?4:2);
   if(kind==='villaBoundaryOverflow')edge(x);
   if(overlap&&gap<0)pad(a,70,-gap,10,orange,blue);

  }
  dimension([x,80],[a,80]);break;
 }
 case 'mainSetback':{
  const x=25+ratio*30;strip(17);pad(x,18,34,59,'#2d475c');house(x+2,20,27,22,25,3);
  for(let i=0;i<3;i++)car(x+2+i*10,53);
  dimension([25,78],[x,78]);break;
 }
 case 'villaRows':{
  row(18);row(82);for(let j=0;j<Math.round(v);j++)for(let i=0;i<4;i++)house(8+i*22,29+j*23,17,18,13);
  dimension([96,28],[96,28+v*22]);break;
 }
 case 'villaMaxBuildings':case 'MaxBuildings':{
  const count=Math.max(1,Math.round(16*ratio));row(49);
  for(let j=0;j<4;j++)for(let i=0;i<4;i++){
   const x=10+21*i,y=6+j*18+(j>1?16:0);
   if(j*4+i<count)house(x,y,14,13,kind==='MaxBuildings'?19:10,kind==='MaxBuildings'?3:1);
   else pad(x,y,14,13,'#20384c','#527488');
  }break;
 }
 case 'Height':case 'Footprint':case 'Homes':case 'Angle':{
  const size=kind==='Footprint'?40*Math.sqrt(ratio):30,h=kind==='Height'?46*ratio:31;
  row(82);pad(21,22,57,53,'#264257');
  const y=50-size/2;
  house(50-size/2,y,size,kind==='Angle'?17:size,h,Math.max(2,Math.round(h/8)),kind==='Homes'&&ratio>.75,kind==='Angle'?v*Math.PI/180:0);
  if(kind==='Height')dimension([72,68],[72,68,h]);
  if(kind==='Footprint')dimension([50-size/2,74],[50+size/2,74]);
  if(kind==='Angle'){const t=v*Math.PI/180;line(arc(50,42,31,0,v),blue,3);line([[50,42,32],[50+22*Math.cos(t),42+22*Math.sin(t),32]],chalk,2)}
  if(kind==='Homes')for(let i=0;i<(Math.round(6*ratio));i++){const x=31+i*7;line([[x,74],[x,74,6]],blue,3);dot([x,74,8],2.2,blue,'white')}
  break;
 }
 case 'FacilityWidth':case 'FacilityDepth':{
  const w=kind==='FacilityWidth'?64*ratio:42,h=kind==='FacilityDepth'?60*ratio:38;
  row(85);pad(18,12,w,h,'#215761','#49c5c4');
  house(19,13,Math.min(20,w-2),Math.min(16,h-2),10,1);
  if(kind==='FacilityWidth')dimension([18,18+h],[18+w,18+h]);else dimension([25+w,12],[25+w,12+h]);break;
 }
 case 'brushDiameter':{
  const r=40*ratio;path(arc(50,50,r),'rgba(48,221,204,.25)',blue,1.6);dimension([50-r,50],[50+r,50]);break;
 }
 case 'fillRadius':{
  const r=46*ratio;
  strip(23);row(69);house(37,14);house(61,14);
  path(arc(50,50,r),'rgba(48,221,204,.2)',blue,1.6,'4 2');
  dot([50,50],3,blue,'white');dimension([50,50],[50+r,50]);break;
 }
 case 'curveRadius':case 'RoadRadius':case 'WalkRadius':case 'curveLength':{
  const walk=kind==='WalkRadius',length=kind==='curveLength',r=length?31:53*ratio,c=21+r;
  const bend=arc(c,c,r,180,270);
  road([[21,95],...bend,[95,21]],walk);
  if(!length)line(bend,blue,1.4);
  house(70,36,18,17,16);
  if(length){
   const section=arc(c,c,r,225-45*ratio,225+45*ratio);
   line(section,chalk,6);line(section,blue,3);for(const a of [section[0],section[24]])dot(a,3,blue,'white');
  }else{line([[21,c],[c,c],[c,21]],chalk,1.6,'3 2');dimension([c,c],bend[12])}
  break;
 }
 case 'surfaceRadius':{
  const r=30*ratio;
  path(ring(13,12,74,75,r),'#324e64','#a6c0cf');
  house(21,23,28,28,22);
  const c=87-r;line(arc(c,c,r,0,90),blue,2);dimension([c,c],arc(c,c,r)[3]);break;
 }
 case 'lineOverlap':case 'parkingGreenWidth':{
  const green=kind==='parkingGreenWidth',gap=green?32*ratio:-20*ratio,a=50-gap/2,b=50+gap/2;
  row(78);pad(6,17,88,49,asphalt);
  for(const x of [a-30,b]){
   pad(x,19,30,45,'#465d71',chalk);
   for(let i=0;i<3;i++){line([[x+10*i,19],[x+10*i,63]],chalk);if((x===b&&i===2)||(x!==b&&i===0)||green)car(x+i*10+2,31)}
  }
  pad(Math.min(a,b),16,Math.abs(gap),50,green?turf:orange,chalk);
  if(green)for(const y of [23,36,49])tree(50,y,5);
  dimension([a,60],[b,60]);break;
 }
 case 'landscapeDensity':{
  road([[8,75],[74,75],[74,8]],true);house(11,12,22,22,17);
  const spots:Pt[]=[];
  for(let j=0;j<6;j++)for(let i=0;i<6;i++){
   const x=10+16*i+3*(j%2),y=10+16*j;
   if(x>36||y>36)spots.push([x,y]);
  }
  spots.filter((_,i)=>(i*13)%spots.length<Math.round(spots.length*ratio)).sort((a,b)=>a[0]+a[1]-b[0]-b[1]).forEach(([x,y])=>tree(x,y,5+(x+y)%3));break;
 }
 case 'entranceLength':case 'EntranceInset':{
  const y=80-57*ratio;row(87);road([[49,87],[49,y]]);road([[14,y],[86,y]]);
  for(const x of [14,68])house(x,y-22,17,13,15);
  dimension([62,80],[62,y]);break;
 }
 case 'PackingStep':case 'WalkCell':{
  const step=Math.max(8,24*ratio);
  row(86);house(10,15,21,22,22);
  for(let i=0;(i+1)*step<=60;i++)for(let j=0;(j+1)*step<=68;j++){
   const x=37+i*step,y=10+j*step;
   if(kind==='PackingStep')dot([x,y],1.8,teal,chalk);else pad(x,y,step,step,i===1&&j===1?'#28887e':'#213f50',teal);
  }
  dimension([37,10+step],[37+step,10+step]);break;
 }
 case 'CurveGap':{
  const g=38*ratio,a=50-g/2,b=a+g;
  road([[a-18,94],...arc(a,68,18,180,270),[b,50],...arc(b,32,18,90,0),[b+18,6]]);
  house(13,19);house(66,66);dimension([a,50],[b,50]);break;
 }
 case 'BranchGap':case 'TurnaroundGap':{
  const g=kind==='BranchGap'?32+32*ratio:40+24*ratio;
  row(80);for(const x of [50-g/2,50+g/2]){
   road([[x,80],[x,42]]);road(arc(x,32,11));
  }
  const r=kind==='BranchGap'?0:20,y=r?32:61;
  dimension([50-g/2+r,y],[50+g/2-r,y]);break;
 }
 case 'ParallelGap':case 'villaMainSpacing':case 'WalkParallelGap':case 'CrossWalkGap':case 'RoadWalkGap':case 'FrontCurveGap':{
  const walk=kind.includes('Walk'),both=walk&&kind!=='RoadWalkGap',front=kind==='FrontCurveGap',edgeGap=kind==='RoadWalkGap';
  const a=18,b=a+(walk?12:22)+(front?30:walk?39:45)*ratio;
  road([[4,a],[96,a]],both);
  if(front)road([[5,b],[60,b],...arc(60,b+20,20,-90,0),[80,96]]);
  else road([[4,b],[96,b]],walk);
  if(kind==='CrossWalkGap')road([[18,a],[18,91]],true);
  if(kind==='villaMainSpacing')for(let i=0;i<(ratio>.6?2:1);i++)for(let j=0;j<3;j++)house(10+20*j,29+21*i,16,15,13);
  else{house(14,Math.min(80,b+10),20,15,18);}
  const inset=kind==='WalkParallelGap'?4:0;
  dimension([front?49:78,a+(edgeGap?9:inset)],[front?49:78,b-(edgeGap?4:inset)]);break;
 }
 case 'WalkApproachAngle':{
  const t=v*Math.PI/180;
  row(74);road([[38,74],[38+63*Math.cos(t),74-63*Math.sin(t)]],true);house(9,22);
  line(arc(38,74,27,-v,0),blue,3);dot([38,74],3,blue,'white');break;
 }
 case 'ApproachExclusion':case 'JunctionExclusion':{
  const r=29*ratio;row(79);road([[50,6],[50,79]],true);road([[9,46],[92,46]],true);
  const y=kind==='ApproachExclusion'?70:46;
  path(arc(50,y,r),'rgba(48,221,204,.24)','#51f4df',1.6,'4 2');dimension([50,y],[50+r,y]);break;
 }
 case 'LoopBridgeGap':{
  const g=34*ratio;
  for(const x of [5,50+g/2]){road(ring(x,16,45-g/2,68,10),true);house(x+6,30,15,21,15);}
  road([[50-g/2,65],[50+g/2,65]],true);dimension([50-g/2,65],[50+g/2,65]);break;
 }
 case 'CrossAreaPercent':{
  const w=76*Math.sqrt(ratio),x=50-w/2;
  path(ring(x,x,w,w,9),'#245663');road(ring(x,x,w,w,9),true);
  road([[x,50],[x+w,50]],true);
  dimension([x,55],[x+w,55]);break;
 }
 }
 return <svg viewBox="0 0 216 142" aria-hidden="true">{sheet}{shapes}</svg>;
}
