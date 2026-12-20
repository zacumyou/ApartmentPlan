// Respond to the native Button's input-hint binding with the mouse-only fixture.
const gameEvents=host['cohtml/cohtml'];
for(const id of ['input.hints','input.actionContext','input.activeActions'])gameEvents.on(id+'.subscribeMapEntry',key=>gameEvents.trigger(id+'.updateMapEntry',key,null));
const $=id=>document.getElementById(id),h=React.createElement;
const bindings=new Map(), subscribers=new Set();
const translate=(key,fallback)=>translations[key]??fallback??key;
const assets=Array.from({length:14},(_,i)=>({Id:'sample'+i,Name:i<4?'CS KR 2x2 주택 '+(i+1):'한빛 아파트 '+(i+1),Width:i<4?16:48,Depth:i<4?16:32,Homes:i<4?4:120,Height:i<4?12:72,Footprint:i<4?160:960}));
const defaults=()=>({open:true,mode:'preview',planMode:0,points:4,entrances:1,hasDraft:true,canSave:true,autoCalculate:true,selected:['sample0','sample6'],snaps:Array(7).fill(true),saved:[],networks:[],areas:{0:6700,1:2200,3:1400},tower:{parking:'sample0',rules:['BuildingGap','Angle','BuildingBoundary'].map((id,i)=>({id,defaultValue:[20,45,4][i],value:[18,45,4][i],min:0,max:[50,360,20][i],step:1})),surfaces:[]},status:'AP.Ready'});
let state=defaults(),timer,history=[];
function publish(){
 state.boundaryValid=state.points>=3;state.canReviewLayout=!!(state.entrances&&state.selected.length&&state.hasDraft&&!state.calculating&&!state.layoutOutdated);
 state.population=state.hasDraft?state.selected.length*382:0;state.homes=state.hasDraft?state.selected.length*168:0;state.far=state.hasDraft?state.selected.length*92.6:0;
 bindings.set('state',JSON.stringify(state));bindings.set('catalog',JSON.stringify(assets));subscribers.forEach(fn=>fn());
}
function scene(name){
 clearInterval(timer);$('scene').value=name;Object.assign(state,{open:true,nativeBusy:name==='loading',catalogLoading:name==='catalog',calculating:name==='calc',nativeActive:['native','loading'].includes(name),nativeValid:true,nativeCommitted:false,mode:['boundary','entrance'].includes(name)?name:'preview',hasDraft:name!=='boundary',nativeProgress:+$('progress').value,canSave:name!=='boundary',status:name==='boundary'?'AP.Draw':name==='entrance'?'AP.PickEntrance':'AP.Ready'});if(name==='demolished')Object.assign(state,{mode:'boundary',points:0,entrances:0,hasDraft:false,canSave:false,status:'AP.DemolitionApplied'});
 history=[];state.canRedo=false;publish()
}
function animate(){
 $('progress').value=0;$('percent').value='0%';scene('loading');timer=setInterval(()=>{const n=Math.min(100,state.nativeProgress+2);$('progress').value=n;$('percent').value=n+'%';state.nativeProgress=n;publish();if(n===100){clearInterval(timer);state.nativeBusy=false;state.nativeActive=false;state.nativeCommitted=true;publish()}},90)
}
function input(){if(state.nativeBusy||!['boundary','entrance'].includes(state.mode))return;state[state.mode==='boundary'?'points':'entrances']++;history=[];state.canRedo=false;$('feedback').textContent='꼭짓점 '+state.points+' · 입구 '+state.entrances;publish()}
function command(k,v){
 const field=state.mode==='boundary'?'points':'entrances';
 switch(k){
 case 'menu':state.open=!state.open;break;case 'close':state.open=false;break;
 case 'landscapeOpen':case 'landscapeClose':state.landscape={selected:[],density:12,open:k==='landscapeOpen'};break;
 case 'planMode':state.planMode=+v;$('type').value=v;break;
 case 'new':state.points=0;state.entrances=0;scene('boundary');return;
 case 'edit':scene('boundary');return;case 'finish':case 'entrance':scene('entrance');return;
 case 'finishEntrances':case 'nativeCancel':scene('preview');return;
 case 'nativePreview':scene('native');return;case 'nativeApply':animate();return;
 case 'rebuild':scene('calc');timer=setTimeout(()=>scene('preview'),1400);return;
 case 'undo':if(state[field]>0){state[field]--;history.push(field)}state.canRedo=!!history.length;break;
 case 'redo':if(history.length)state[history.pop()]++;state.canRedo=!!history.length;break;
 case 'snap':{const i=['Roads','Buildings','Lots','Grid','Directions','Guides'].indexOf(v);if(i<0)state.snaps.fill(!state.snaps.slice(0,6).every(Boolean));else state.snaps[i]=!state.snaps[i];break}
 case 'autoCalculate':state.autoCalculate=!state.autoCalculate;break;
 case 'select':state.selected=state.selected.includes(v)?state.selected.filter(x=>x!==v):[...state.selected,v];break;
 case 'clearAssets':state.selected=[];break;
 case 'save':state.saved.push({id:state.saved.length+1,name:'테스트 계획도 '+(state.saved.length+1)});break;
 case 'towerParking':state.tower.parking=v;state.status='AP.Ready';break;
 case 'villaDetect':state.entrances=1;break;
 case 'rotateAll':state.allAngle=+v;break;
 case 'rotateBuilding':if(state.buildingEditor)state.buildingEditor.angle=+v.split('|')[1];break;
 case 'towerRule':{const [id,n]=v.split('|');const rule=state.tower.rules.find(x=>x.id===id);if(rule)rule.value=+n;break}
 default:if(v!==''&&Number.isFinite(Number(v)))state[k]=Number(v);else {$('feedback').textContent='더미 환경에서 생략한 게임 명령 · '+k;return}
 }publish()
}
window['cs2/api']={bindValue:(_,key,fallback)=>({key,fallback}),useValue:b=>{const [,update]=React.useReducer(x=>x+1,0);React.useEffect(()=>{subscribers.add(update);return()=>subscribers.delete(update)},[]);return bindings.get(b.key)??b.fallback},trigger:(_,k,c,v)=>{if(k==='command')command(c,v);if(k==='trace'&&c==='render.failed')console.error(v)}};
window['cs2/l10n']={useLocalization:()=>({translate})};window['cs2/modding']=host['cs2/modding'];window['cs2/input']={InputActionConsumer:()=>null};
function Tooltip({tooltip,children}){const [pos,set]=React.useState(null);return h(React.Fragment,null,React.cloneElement(children,{onMouseEnter:e=>{children.props.onMouseEnter?.(e);set([Math.min(innerWidth-245,e.clientX+12),Math.min(innerHeight-120,e.clientY+18)])},onMouseLeave:e=>{children.props.onMouseLeave?.(e);set(null)}}),pos&&ReactDOM.createPortal(h('div',{className:'test-tip',style:{left:pos[0],top:pos[1]}},tooltip),document.body))}
window['cs2/ui']={...host['cs2/ui'],Button:host['cs2/ui'].Button,Tooltip,Scrollable:host['cs2/ui'].Scrollable,FloatingButton:({onSelect})=>h('button',{onClick:onSelect,style:{position:'fixed',bottom:10,left:12,fontSize:14}},'Apartment Plan')};
$('scene').onchange=e=>scene(e.target.value);$('type').onchange=e=>command('planMode',e.target.value);$('scale').onchange=e=>{
 const factor=parseInt(e.target.value)/100;
 const root=document.documentElement;root.style.fontSize='';
 if(factor!==1)root.style.fontSize='min('+(.0925926*factor)+'vh,'+(.0520833*factor)+'vw)'
};$('progress').oninput=e=>{$('percent').value=e.target.value+'%';scene('loading')};$('play').onclick=animate;$('point').onclick=input;$('reset').onclick=()=>{state=defaults();$('type').value='0';$('progress').value=100;$('percent').value='100%';$('feedback').textContent='';scene('loading')};
scene('loading');
