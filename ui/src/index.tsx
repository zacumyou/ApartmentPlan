import {ValueUnit,UnitControls} from "../units/ValueUnit.jsx";
import {detailScene} from './detail-scene';
import snapAll from './icons/native-snap/All.svg';
import snapNetSide from './icons/native-snap/NetSide.svg';
import snapLotGrid from './icons/native-snap/LotGrid.svg';
import snapStraightDirection from './icons/native-snap/StraightDirection.svg';
import snapObjectSide from './icons/native-snap/ObjectSide.svg';
import snapGuideLines from './icons/native-snap/GuideLines.svg';
import snapZoneGrid from './icons/native-snap/ZoneGrid.svg';
import './panel-layout.js';
import React from 'react';
import {orderNetworks,roadWidthLabel,canSelectNetwork,NetworkFilter} from './network-list';
import {getModule,ModRegistrar} from 'cs2/modding';
import {bindValue,useValue,trigger} from 'cs2/api';
import {Button,FloatingButton,Tooltip,Scrollable,PanelSection,PanelSectionRow} from 'cs2/ui';
import {useLocalization} from 'cs2/l10n';
import styles from './plan.module.css';
import icon from './plan.svg';
import menuIcon from './apartment-menu.svg';

const formatInteger=(value:number)=>Math.round(value).toString().replace(/\B(?=(\d{3})+(?!\d))/g,',');
import glyphs from './icons';
import en from '../../lang/en-US.json';
import {trace} from './trace';
import {PanelDismiss} from './panel-dismiss';
import {assetName,assetMatches} from './asset-name';
import {useAssetCatalog} from './use-asset-catalog';
import {usePanelPlacement} from './use-panel-placement';
const state$=bindValue<string>('ApartmentPlan','state','{}');
const hint$=bindValue<string>('ApartmentPlan','hint','');
const catalog$=bindValue<string>('ApartmentPlan','catalog','[]');
const nameLabels$=bindValue<string>('ApartmentPlan','nameLabels','[]');
type NameLabel={text:string;x:number;y:number;size:number;scale:number;index:number;token:number;editable:boolean};
function NameLabels(){
 const raw=useValue(nameLabels$);
 const labels=React.useMemo<NameLabel[]>(()=>{try{return JSON.parse(raw)||[]}catch{return []}},[raw]);
 const editable=labels.some(label=>label.editable);
 React.useEffect(()=>()=>trigger('ApartmentPlan','focus',false),[editable]);
 return <div className={styles.nameLayer}>{labels.map((label,i)=><div key={i} className={styles.nameLabel} dir="auto" role={label.editable?'button':undefined} style={{left:label.x*100+'%',top:label.y*100+'%',fontSize:label.size*100+'vh',transform:'translate(-50%,-50%) scale('+(label.scale??1)+')',pointerEvents:label.editable?'auto':'none'}} onMouseEnter={()=>{if(label.editable)trigger('ApartmentPlan','focus',true)}} onMouseLeave={()=>{if(label.editable)trigger('ApartmentPlan','focus',false)}} onClick={e=>{if(label.editable){e.stopPropagation();command('pickLabel',label.token+'|'+label.index)}}}>{label.text.split('\n').map((line,n)=><span key={n}>{line}</span>)}</div>)}</div>;
}
const command=(c:string,v='')=>{trace('command.send',c+' value='+v.slice(0,500));trigger('ApartmentPlan','command',c,v)};
type Pack={Id:string;NameKey?:string};
type Asset={Packs?:Pack[];Builtin?:boolean;Subscribed?:boolean;Id:string;Name:string;NameKey?:string;Icon:string;Width:number;Depth:number;GeometryWidth?:number;GeometryDepth?:number;Height:number;Footprint:number;Homes:number};
type Stored={listed?:boolean;name?:string;canDelete?:boolean;deleteReason?:string;parked?:number|null;occupiedHomes?:number|null;parkingCapacity?:number|null;homeCapacity?:number|null;owned?:number;built?:boolean;id:number;area:number;far:number;homes:number;buildings:number;parking:number|null;editable:boolean;legacy:boolean};
type Landscape={placement?:number;count?:number;locked?:boolean;open:boolean;trees:{Id:string;Name:string;NameKey?:string;Icon:string}[];selected:string[];enabled:boolean;ages:number;density:number;grassAvailable:boolean;grass:boolean;grassStatus:string};
type State={slabAngle?:number;collapsedDetails?:string[];boundaryValid?:boolean;canReviewLayout?:boolean;canRedo?:boolean;hasDraft?:boolean;canForceBuilding?:boolean;allAngle?:number;buildingEditor?:{x:number;y:number;current:string;angle?:number;index?:number};recentNetworks?:string;autoCalculate?:boolean;layoutOutdated?:boolean;generateSurfaceParking?:boolean;parkingInOpenSpace?:boolean;compoundEditing?:boolean;canForceDemolition?:boolean;canDeleteAllPlans?:boolean;layoutReasons?:Record<string,number>;migration?:{plan:number;count:number;skipped:number;applied:number;status:string};canBrush?:boolean;brushed?:boolean;brushDiameter?:number;fillRadius?:number;canFill?:boolean;recentBuildingAssets?:string;entranceClose?:boolean;tower?:{rules?:{id:string;value:number;defaultValue:number;min:number;max:number;step:number}[];parking:string;surface:string;entranceSurface:string;paving:boolean;facility:boolean;turn:number;surfaces:{Id:string;NameKey?:string}[]};villaCentralRoad?:boolean;villaExistingRoadsOnly?:boolean;villaRoadDensity?:number;villaFollowBoundary?:boolean;planMode?:number;villaMesh?:boolean;villaGap?:number;villaRoadOverlap?:number;villaBoundaryOverflow?:number;villaReduction?:number;villaMainSpacing?:number;villaRows?:number;villaMaxBuildings?:number;villaBoundary?:number;villaSetback?:number;villaConnectionDistance?:number;villaConnections?:{Side:number;Junction:boolean;Disabled:boolean}[];limit?:{current:number;maximum:number};grassSurfaces?:boolean;nativeProgress?:number;nativeBusy?:boolean;buildingPattern?:number;mainTJunctions?:boolean;statusError?:boolean;diagnosticCopyState?:number;diagnosticShareStatus?:string;diagnosticShareBusy?:boolean;catalogLoading?:boolean;catalogCount?:number;lotTiles?:boolean;surfaceRadius?:number;landscape?:Landscape;canDelete?:boolean;deleteReason?:string;mainSetback?:number;boundaryMargin?:number;calculating?:boolean;alternating?:boolean;population?:number|null;householdAverage?:number;pendingRoads?:number;roadCurved?:boolean;roadPoints?:number;roads?:number;nativeDemolition?:boolean;inspector?:Stored;editingPlan?:number;curveLength?:number;curveRadius?:number;decalGap?:number;lineOverlap?:number;parkingPitch?:number;parkingGreen?:boolean;parkingGreenWidth?:number;networks?:{Id:string;Name?:string;RoadBuilder?:boolean;Builtin?:boolean;Icon?:string;Width:number;Path:boolean;Car:boolean;Walk:boolean;BuildingAccess:boolean;TwoWay:boolean;Internal:boolean}[];mainNetwork?:string;aisleNetwork?:string;walkNetwork?:string;nativeActive?:boolean;nativeValid?:boolean;nativeReport?:string;nativeMetrics?:Record<string,number>;nativeNotice?:string;nativeCommitted?:boolean;nativeAuditAvailable?:boolean;cornerMode?:number;requireBuildingRoad?:boolean;parkingAccessFailures?:number;requireFrontParking?:boolean;accessFailures?:number;entrances?:number;zones?:number;zonePoints?:number;replacement?:string;snaps?:boolean[];open?:boolean;mode?:string;status?:string;points?:number;entrance?:number;selected?:string[];area?:number;far?:number;homes?:number;shortfall?:number[];areas?:Record<string,number>;saved?:Pick<Stored,"id"|"name"|"canDelete">[];colors?:string[];canSave?:boolean};
function useStateData():State{const raw=useValue(state$);return React.useMemo(()=>{try{return JSON.parse(raw)||{}}catch{return {}}},[raw]);}
const Glyph=({name}:{name:string})=><img className={styles.glyph} src={glyphs[name]||icon} alt=""/>;
// Shared switch: label left, dedicated 42x24 button right (TunnelStylePacks baseline).
function Switch({label,on,run,disabled=false}:{label:string;on:boolean;run:()=>void;disabled?:boolean}){
 return <div className={styles.check}><span className={styles.switchLabel+' '+(disabled?styles.switchDisabled:'')}>{label}</span><Button className={styles.switchTrack} role="switch" aria-label={label} aria-checked={on} disabled={disabled} onSelect={run}><span className={styles.switchThumb} aria-hidden="true"/></Button></div>;
}
// Completion is shown briefly; percentages are native work milestones, not elapsed time.
function useLoading(s:State,localizing=false){
 const busy=!!(s.nativeBusy||s.calculating||s.catalogLoading||localizing);
 const previous=React.useRef(false),[complete,setComplete]=React.useState(false);
 React.useEffect(()=>{let timer:ReturnType<typeof setTimeout>|undefined;
  if(busy||s.statusError)setComplete(false);
  else if(previous.current&&!s.statusError){setComplete(true);timer=setTimeout(()=>setComplete(false),350);}
  previous.current=busy;return()=>{if(timer)clearTimeout(timer)};
 },[busy,s.statusError]);
 const locked=busy||complete;
 const stop=(e:React.SyntheticEvent)=>{if(locked){e.preventDefault();e.stopPropagation();}};
 return {locked,catalog:!!(s.catalogLoading||localizing),progress:complete?100:s.nativeBusy?s.nativeProgress:undefined,
  events:{'aria-busy':locked,onClickCapture:stop,onMouseDownCapture:stop,onMouseUpCapture:stop,onKeyDownCapture:stop,onKeyUpCapture:stop,onChangeCapture:stop,onWheelCapture:stop}};
}
function visibleNotice(s:State){
 return s.nativeNotice&&s.nativeNotice!==s.status&&s.status!=='AP.DemolitionApplied'&&s.nativeNotice!=='AP.DemolishHint';
}
function Loading({s,loading,t}:{s:State;loading:ReturnType<typeof useLoading>;t:(k:string)=>string}){
 const [visible,setVisible]=React.useState(loading.locked);
 React.useEffect(()=>{if(loading.locked){setVisible(true);return;}const timer=setTimeout(()=>setVisible(false),180);return()=>clearTimeout(timer);},[loading.locked]);
 if(!loading.locked&&!visible)return null;
 const title=s.nativeBusy?'AP.NativeLoadingTitle':loading.catalog?'AP.CatalogLoading':s.alternating?'AP.CalculatingAlternative':'AP.CalculatingTitle';
 const progress=loading.progress;
 return <div className={styles.loadingVeil+(!loading.locked?' '+styles.loadingExit:'')} role="status">
  <div className={styles.progressRing} role="progressbar" aria-label={t(title)} aria-valuemin={0} aria-valuemax={100} aria-valuenow={progress}>
   <div className={styles.rayWheel+(progress===undefined?' '+styles.turning:'')} aria-hidden="true">
    {Array.from({length:60},(_,i)=>{
     const level=progress===undefined?Math.max(0,1-i/18):Math.max(0,Math.min(1,(progress*.63-i)/4));
     const palette=[[155,147,237],[152,156,236],[137,169,237],[123,181,236],[117,189,222],[117,198,210]];
     const color=palette[Math.floor(i/10)].map((channel,k)=>Math.round([72,82,95][k]+(channel-[72,82,95][k])*level)).join(',');
     return <div key={i} className={styles.rayAxis} style={{transform:'rotate('+i*6+'deg)'}}><i className={styles.rayColor} style={{transform:'scaleY('+(0.67+0.33*level)+')',backgroundImage:'linear-gradient(to top,rgba('+color+',0),rgba('+color+',0.26) 40%,rgb('+color+'))'}}/></div>
    })}
   </div>
   <div className={styles.ringCaption}>{progress!==undefined&&<b><ValueUnit value={Math.round(progress)} unit="%"/></b>}<span>{progress===100?t('AP.LoadingComplete'):t(title)}</span></div>
  </div></div>;
}
function MenuButton(){const s=useStateData();return <Tooltip tooltip="Apartment Plan"><FloatingButton src={menuIcon} tinted={false} selected={!!s.open} onSelect={()=>command('menu')}/></Tooltip>}
function Panel(){
 React.useLayoutEffect(()=>{const node=document.querySelector('[data-ap-panel]'); window.csPanelLayoutV1.add(node); window.csPanelLayoutV1.moved(node);});
 const s=useStateData(),hint=useValue(hint$),rawCatalog=useValue(catalog$);
 const {translate}=useLocalization();const t=(k:string)=>translate(k,(en as Record<string,string>)[k]||k)||k;
 const {assets,loading:localizing}=useAssetCatalog<Asset>(rawCatalog,translate);
 const p=usePanelPlacement(!!s.open);const loading=useLoading(s,localizing);
 const [networkQuery,setNetworkQuery]=React.useState('');
 const [networkPage,setNetworkPage]=React.useState(0);
 const [networkFilter,setNetworkFilter]=React.useState<NetworkFilter>('all');
 const [selectedOnly,setSelectedOnly]=React.useState(false),[networkOpen,setNetworkOpen]=React.useState('');
 React.useEffect(()=>setNetworkPage(0),[networkQuery,networkOpen,networkFilter,s.mainNetwork,s.aisleNetwork,s.walkNetwork]);
 const [query,setQuery]=React.useState(''),[all,setAll]=React.useState(false),[page,setPage]=React.useState(0),[tab,setTab]=React.useState('assets');
 const [correction,setCorrection]=React.useState<string|null>(null),[ready,setReady]=React.useState(false);
 React.useEffect(()=>{try{const v=JSON.parse(localStorage.getItem('ApartmentPlan.catalog')||localStorage.getItem('ApartmentPlan.panel')||'{}');setQuery(typeof v.query==='string'?v.query:'');setAll(!!v.all);}catch{}setReady(true);},[]);
 React.useEffect(()=>{if(ready)try{localStorage.setItem('ApartmentPlan.catalog',JSON.stringify({query,all,tab}));}catch{}},[query,all,tab,ready]);
 const villa=s.planMode===1,tower=s.planMode===2;
 const selected=s.selected||[];const selectionKey=selected.join('\u0000');
 const orderedAssets=React.useMemo(()=>{
  let recent:unknown;try{recent=JSON.parse(s.recentBuildingAssets||'[]');}catch{recent=[];}
  const ranks=new Map<string,number>();if(Array.isArray(recent))recent.forEach((id,i)=>{if(typeof id==='string'&&!ranks.has(id))ranks.set(id,i);});
  return assets.map((asset,index)=>({asset,index})).sort((a,b)=>(ranks.get(a.asset.Id)??Infinity)-(ranks.get(b.asset.Id)??Infinity)||Number(!!b.asset.Subscribed)-Number(!!a.asset.Subscribed)||a.index-b.index).map(x=>x.asset);
 },[assets,s.recentBuildingAssets]);
 const [plotSize,setPlotSize]=React.useState(''),[assetPack,setAssetPack]=React.useState(''),[assetSource,setAssetSource]=React.useState('');
 const [filterOpen,setFilterOpen]=React.useState(''),[filterPage,setFilterPage]=React.useState(0);
 const sizeOf=(a:Asset)=>Math.round(a.Width/8)+'×'+Math.round(a.Depth/8);
 const filterChoices=React.useMemo(()=>{
  const sizes=new Map<string,number>(),packs=new Map<string,string>();
  for(const a of assets){
   sizes.set(sizeOf(a),a.Width*10000+a.Depth);
   for(const p of a.Packs||[])packs.set(p.Id,p.NameKey?translate(p.NameKey,p.Id)||p.Id:p.Id);
  }
  return {size:Array.from(sizes.keys()).sort((a,b)=>sizes.get(a)!-sizes.get(b)!).map(v=>[v,v]),
   pack:Array.from(packs).sort((a,b)=>a[1]<b[1]?-1:a[1]>b[1]?1:0)};
 },[assets,translate]);
 const matches=React.useMemo(()=>{
  const ids=new Set(selected);
  return orderedAssets.filter(a=>{
   if(selectedOnly&&!ids.has(a.Id))return false;
   // The CS KR 2x2 shortcut limits bulk selection only. Browsing is source-neutral.
   if((!all&&!(a.Homes>0))||(villa&&/Rural/i.test(a.Id+" "+a.Name)))return false;
   if(plotSize&&sizeOf(a)!==plotSize)return false;
   if(assetPack&&!(assetPack===":none:"?!a.Packs?.length:a.Packs?.some(p=>p.Id===assetPack)))return false;
   if(assetSource&&(a.Subscribed?"pdx":a.Builtin?"builtin":"local")!==assetSource)return false;
   return assetMatches(a,query);
  });
 },[orderedAssets,selectedOnly,selectionKey,all,query,villa,plotSize,assetPack,assetSource]);
 const assetsPerPage=6;
 const pages=Math.max(1,Math.ceil(matches.length/assetsPerPage)),current=Math.min(page,pages-1);
 React.useEffect(()=>setPage(0),[query,all,selectedOnly,plotSize,assetPack,assetSource]);
 React.useEffect(()=>setPage(v=>Math.min(v,pages-1)),[pages]);
 React.useEffect(()=>{if(s.mode==='replace')setTab('assets');},[s.mode]);
 const sideRef=React.useRef<HTMLDivElement>(null);
 const sideHeader=React.useRef<HTMLDivElement>(null);
 const sideViewport=React.useRef<HTMLDivElement>(null);
 const sideBody=React.useRef<HTMLDivElement>(null);
 const foldedGroups=s.collapsedDetails?.filter(key=>key.startsWith((s.planMode??0)+':')).join(',')||'';
 React.useLayoutEffect(()=>{
  const main=p.shell.current,side=sideRef.current;
  const header=sideHeader.current,viewportElement=sideViewport.current,body=sideBody.current;
  if(!main||!side||!header||!viewportElement||!body)return;
  let shift=0;
  const pixels=(node:HTMLElement,property:'top'|'left'|'maxWidth'|'height'|'width',value:number)=>{
   const css=Math.floor(value)+'px';
   if(node.style[property]!==css)node.style[property]=css;
  };
  const place=()=>{
   const gap=8,viewport=window.innerWidth;
   pixels(main,'maxWidth',viewport*.65-gap);
   pixels(side,'maxWidth',viewport*.35);
   const r=main.getBoundingClientRect(),w=side.getBoundingClientRect().width;
   if(!r.width||!w)return;
   const origin=r.left-shift,freeRight=viewport-origin-r.width;
   const leftSide=origin>=w+gap||(freeRight<w+gap&&origin>=freeRight);
   const x=leftSide?Math.max(w+gap,Math.min(origin,viewport-r.width)):Math.max(0,Math.min(origin,viewport-r.width-w-gap));
   shift=x-origin;
   const transform='translateX('+shift+'px)';
   if(main.style.transform!==transform)main.style.transform=transform;
   pixels(side,'left',leftSide?x-w-gap:x+r.width+gap);
   const top=Math.max(0,r.top);
   pixels(side,'top',top);
   // Gameface's inner Scrollable uses max-height:100%. Give its parent a
   // definite height so the scroll content cannot resolve that to auto.
   const available=Math.min(window.innerHeight*.70,window.innerHeight-top-gap)-header.offsetHeight;
   if(tab==='rules'){
    // Keep the scrolling controls independent of hover and scrollbar layout.
    pixels(body,'width',viewportElement.clientWidth-16);
    const height=foldedGroups&&body.offsetHeight>0?Math.min(body.offsetHeight,available):available;
    pixels(viewportElement,'height',Math.max(0,height));
   }else{body.style.width='';pixels(viewportElement,'height',Math.min(body.offsetHeight,Math.max(0,available)));}
  };
  place();
  const timer=window.setInterval(place,150);
  window.addEventListener('resize',place);
  return()=>{window.clearInterval(timer);window.removeEventListener('resize',place);main.style.transform='';main.style.maxWidth='';};
 },[tab,s.open,p.collapsed,loading.locked,p.layout,p.position,foldedGroups]);
 const [correctionsOpen,setCorrectionsOpen]=React.useState(false);
 const [parkingPicker,setParkingPicker]=React.useState(false);
 const [manage,setManage]=React.useState(false),[confirmNew,setConfirmNew]=React.useState(false);
 React.useEffect(()=>{setManage(false);setConfirmNew(false)},[s.mode,s.planMode,s.open,s.nativeActive]);
 const [chosenPage,setChosenPage]=React.useState(0);
 const chosen=React.useMemo(()=>{if(!s.open)return [];const ids=new Set(selected);return assets.filter(a=>ids.has(a.Id));},[s.open,assets,selectionKey]);
 const chosenPages=Math.max(1,Math.ceil(chosen.length/4)),chosenCurrent=Math.min(chosenPage,chosenPages-1);
 React.useEffect(()=>setChosenPage(0),[s.planMode]);
 if(!s.open)return null;
 const mini=(label:string,name:string,run:()=>void,disabled=false,active=false)=><Tooltip tooltip={t(label)}><Button className={styles.small+' '+(active?styles.selected:'')} aria-label={t(label)} disabled={disabled} selected={active} onSelect={run}><Glyph name={name}/></Button></Tooltip>;
 const action=(key:string,name:string,disabled=false,active=false)=><Tooltip tooltip={t(s.compoundEditing&&key==='nativePreview'?'AP.PreviewReplacement':s.compoundEditing&&key==='nativeApply'?'AP.ApplyReplacement':key==='finish'&&s.mode==='road'?'AP.RoadFinish':key==='pickBuilding'?'AP.BuildingEditor':'AP.'+key)}><Button className={styles.tool+' '+(key==='nativeApply'&& !disabled?styles.confirmBuild+' ':'')+(active?styles.selected:'')+(((key==='finish'&&s.mode==='road')||(key==='finishEntrances'&&s.mode==='entrance'))&&!disabled?' '+styles.roadConfirm:'')} aria-label={t(s.compoundEditing&&key==='nativePreview'?'AP.PreviewReplacement':s.compoundEditing&&key==='nativeApply'?'AP.ApplyReplacement':key==='finish'&&s.mode==='road'?'AP.RoadFinish':key==='pickBuilding'?'AP.BuildingEditor':'AP.'+key)} disabled={disabled} selected={active} onSelect={()=>command(key)}><Glyph name={name}/><span>{t(s.compoundEditing&&key==='nativePreview'?'AP.PreviewReplacement':s.compoundEditing&&key==='nativeApply'?'AP.ApplyReplacement':key==='finish'&&s.mode==='road'?'AP.RoadFinish':key==='pickBuilding'?'AP.BuildingEditor':'AP.'+key)}</span></Button></Tooltip>;
 const check=(label:string,on:boolean,run:()=>void,help?:string,disabled=false)=><Tooltip tooltip={t(help||label)}><Switch label={t(label)} on={on} run={run} disabled={disabled}/></Tooltip>;
 const unit=(value:number,kind='area')=><span className={styles.quantity}><span>{kind==='percent'?value.toFixed(1):formatInteger(value)}</span><Glyph name={kind==='percent'?'percent':'square-metre'}/></span>;
 const info=(label:string)=>mini(label,'info',()=>{});
 const networks=s.networks||[];
 const networkName=(id?:string)=>id?(translate(`Assets.NAME[${id}]`,id==='Small Road'?t('AP.TwoLaneRoad'):(networks.find(n=>n.Id===id)?.Name||id))||id):t('AP.Network.NotReady');
 const networkWidth=(id?:string)=>roadWidthLabel(networks.find(n=>n.Id===id)?.Width,t('AP.Network.NotReady'));
 let recentNetworks:Record<string,unknown>={};try{const parsed=JSON.parse(s.recentNetworks||'{}');if(parsed&&typeof parsed==='object'&&!Array.isArray(parsed))recentNetworks=parsed;}catch{}
 const networkCache=new Map<string,typeof networks>();
 const networkChoices=(role='aisle')=>{
  if(networkCache.has(role))return networkCache.get(role)!;
  const selectedId=role==='main'?s.mainNetwork:role==='pedestrian'?s.walkNetwork:s.aisleNetwork;
  const width=networks.find(n=>n.Id===selectedId)?.Width??(role==='main'?16:role==='pedestrian'?3:8);
  const eligible=networks.filter(n=>assetMatches({Id:n.Id,Name:networkName(n.Id)},networkQuery)).filter(n=>canSelectNetwork(n,role,villa));
  const result=orderNetworks(eligible,networkFilter,selectedId,recentNetworks[role],width,networkName);networkCache.set(role,result);return result;
 };
 const snaps=[['All',-1,snapAll],['Roads',0,snapNetSide],['Lots',2,snapLotGrid],['Directions',4,snapStraightDirection],['Buildings',1,snapObjectSide],['Guides',5,snapGuideLines],['Grid',3,snapZoneGrid]] as const;
 const snapOn=(index:number)=>index<0?[0,1,2,3,4,5].every(i=>!!s.snaps?.[i]):!!s.snaps?.[index];
 const stage=s.nativeActive||s.nativeCommitted?'preview':['boundary','edit','fill','brush'].includes(s.mode||'')?'boundary':s.mode==='entrance'?'entrance':'preview';
 const stageTitle=stage==='boundary'?'AP.BoundaryStage':stage==='entrance'?'AP.EntranceStage':'AP.PreviewStage';
 const statusKey=s.status||'AP.Draw';
 const showStatus=s.statusError||s.canForceDemolition||!['AP.Brush','AP.Draw','AP.EditBoundary','AP.PickEntrance','AP.DrawZone','AP.BuildingEditor','AP.Rotated','AP.PickBuilding','AP.ChooseReplacement','AP.RoadStart','AP.RoadControl','AP.RoadEnd','AP.FillReady','AP.CloseSnap','AP.RoadFinishAtEnd','AP.BoundaryDrag'].includes(statusKey);
 const showHint=['AP.FillEmpty','AP.ManualRoadFit','AP.ExistingEntrance','AP.EntranceNearbyAdvisory'].includes(hint)&&hint!==statusKey&&!(s.entranceClose&&hint==='AP.EntranceNearbyAdvisory');
 const repair=(key:string,glyph:string,run:()=>void)=><Button className={styles.tool} onSelect={run}><Glyph name={glyph}/><span>{t(key)}</span></Button>;
 const revealGroup=(id:string)=>{
  const key=(s.planMode??0)+':'+id;
  if(s.collapsedDetails?.includes(key))command('expandDetail',key);
 };
 const openRules=()=>{setParkingPicker(false);setTab('rules')};
 const flowAction=()=>{
  if(s.alternating)return s.mode==='entrance'?action('finishEntrances','right',true):action('nativePreview','building',true);
  if(!s.entrances)return villa?repair('AP.Villa.Detect','refresh',()=>command('villaDetect')):action('finishEntrances','right',true);
  if(!selected.length||statusKey==='AP.SelectAssets')return repair('AP.Flow.Assets','library',()=>{setSelectedOnly(false);setQuery('');document.getElementById('ap-section-assets')?.scrollIntoView()});
  if(tower&&s.tower?.parking!==":none:"&&!assets.some(a=>a.Id===s.tower?.parking))return repair('AP.Flow.Parking','library',()=>{revealGroup('AP.Detail.Parking');setParkingPicker(true);setTab('rules')});
  if(!tower&&statusKey==='AP.NetworkUnavailable')return repair('AP.Networks','road',()=>{revealGroup('AP.Detail.Networks');setNetworkOpen('main');openRules()});
  if(statusKey==='AP.RoadPackMissing')return action('rebuild','refresh',true);
  if(!s.hasDraft||s.layoutOutdated)return <Button className={styles.tool} disabled={!!s.calculating} onSelect={()=>command('rebuild')}><Glyph name="refresh"/><span>{t('AP.CalculatePlan')}</span></Button>;
  if(s.mode==='entrance')return action('finishEntrances','right',!s.canReviewLayout);
  if(!s.canSave&&(s.accessFailures||['AP.NoBuildingFit','AP.NeedBuildings','AP.Villa.NoConnection'].includes(statusKey)))return repair('AP.MoreRules','right',openRules);
  return action('nativePreview','building',!s.canSave);
 };
 const workflow=<>
   <div className={styles.planTabs} role="tablist" aria-label={t('AP.PlanType')}>{[0,2,1].map(mode=><Button key={mode} role="tab" aria-selected={(s.planMode||0)===mode} selected={(s.planMode||0)===mode} className={styles.planTab+' '+((s.planMode||0)===mode?styles.planTabActive:'')} disabled={!!s.nativeActive} onSelect={()=>{command('planMode',String(mode));setQuery('');setPage(0)}}><span>{t(mode===0?'AP.ApartmentTab':mode===2?'AP.Tower.Tab':'AP.VillaTab')}</span></Button>)}</div>

   <div className={styles.steps}>{['boundary','entrance','preview'].map((k,i)=><React.Fragment key={k}>{i>0&&<Glyph name="right"/>}<span className={stage===k?styles.current:''} aria-current={stage===k?'step':undefined}><b>{i+1}</b>{t('AP.Step.'+k)}</span></React.Fragment>)}</div>
   <div data-ap-tools="true" className={styles.flowHead}><strong>{t(s.nativeActive?(s.nativeDemolition?'AP.Demolish':'AP.nativePreview'):s.nativeCommitted?'AP.LoadingComplete':s.mode==='road'?'AP.road':s.mode==='zone'?'AP.ZoneStage':s.mode==='replace'?'AP.BuildingEditor':villa&&stage==='entrance'&&s.entrances?'AP.Flow.Gates':stageTitle)}</strong>
    <div>{(s.mode==='boundary'||s.mode==='entrance')&&!s.nativeActive&&!s.nativeCommitted&&<>{mini(s.mode==='boundary'?'AP.UndoPoint':'AP.UndoEntrance','undo',()=>command('undo'),!(s.mode==='boundary'?s.points:s.entrances))}{mini(s.mode==='boundary'?'AP.RedoPoint':'AP.RedoEntrance','redo',()=>command('redo'),!s.canRedo)}</>}
    {!s.nativeActive&&<Button className={styles.detailOpen} aria-label={t('AP.Manage')} aria-expanded={manage} onSelect={()=>{setManage(!manage);setConfirmNew(false)}}><Glyph name={manage?'up':'down'}/></Button>}</div></div>
   {manage&&<div className={styles.manageMenu}>
    {confirmNew?<>{action('new','new')}<Button onSelect={()=>setConfirmNew(false)}>{t('AP.UI.Close')}</Button></>:<Button onSelect={()=>setConfirmNew(true)}><Glyph name="new"/>{t('AP.new')}</Button>}
    {!s.nativeCommitted&&<>{action('edit','edit',(s.points||0)<3)}{action('entrance','entrance',!s.boundaryValid)}{!villa&&!tower&&action('road','road',!s.entrances)}{action('pickBuilding','replace',!s.canSave)}</>}
    {mini('AP.DeleteEditingPlan','trash',()=>command('confirmDelete'),!s.canDelete)}
   </div>}
   <div className={styles.flowNav}>
   {s.nativeActive?<>{mini('AP.nativeCancel','left',()=>command('nativeCancel'))}{action(s.nativeDemolition?'nativeDemolishApply':'nativeApply',s.nativeDemolition?'trash':'building',!s.nativeValid&&!(s.nativeDemolition&&s.canForceDemolition))}</>:s.nativeCommitted?action('new','new'):s.mode==='entrance'?<>{mini('AP.BackBoundary','left',()=>command('edit'))}{flowAction()}</>:s.mode==='preview'?<>{mini('AP.BackEntrance','left',()=>command('entrance'))}{flowAction()}</>:s.mode==='brush'&&s.brushed?<>{s.boundaryValid&&mini('AP.EntranceStage','road',()=>command('entrance'),!!s.calculating)}{s.canReviewLayout?action('finishEntrances','right'): <Button className={styles.tool} disabled={!!s.calculating} onSelect={()=>command('finish')}><Glyph name="refresh"/><span>{t('AP.CalculatePlan')}</span></Button>}</>:s.mode==='replace'?action('undo','left'):action('finish','right',s.mode==='zone'?(s.zonePoints||0)<3:s.mode==='road'?!!s.calculating:s.mode==='brush'?!s.brushed:!s.boundaryValid)}
   {!s.nativeActive&&!s.nativeCommitted&&['entrance','preview'].includes(s.mode||'')&&(s.alternating||(s.canReviewLayout&&s.canSave))&&!s.pendingRoads&&
    <Button className={styles.alternateLayout} disabled={!!s.calculating} onSelect={()=>command('alternateLayout')}><Glyph name="refresh"/><span>{t('AP.alternateLayout')}</span></Button>}
   {!s.nativeActive&&!s.nativeCommitted&&!['entrance','preview','brush'].includes(s.mode||'')&&!!s.entrances&&(s.autoCalculate===false||s.layoutOutdated)&&mini('AP.rebuild','refresh',()=>command('rebuild'))}
   </div>
   {!s.nativeActive&&!s.nativeCommitted&&s.hasDraft&&(s.mode==='preview'||s.mode==='replace')&&<Parameter label={t('AP.RotateAll')} value={s.allAngle??0} min={0} max={360} step={1} baseline={0} unit="°" commandName="rotateAll" disabled={!s.canSave}/>}
   {s.mode==='preview'&&!s.nativeActive&&!s.nativeCommitted&&s.hasDraft&&!!((s.allAngle??0)%360)&&<div className={styles.flowNav}>{action('rotateLayout','refresh',!s.canSave||!!s.calculating)}</div>}
   {s.canBrush&&<div className={styles.fillTools}><div className={styles.boundaryMethods}>
    {(['polygon','brush','fill'] as const).map((id,i)=>{const active=s.mode===(id==='polygon'?'boundary':id);return <Button key={id} selected={active} aria-pressed={active} disabled={!!s.calculating||id==='fill'&&!!s.brushed} onSelect={()=>command('boundaryMethod',id)}><Glyph name={id}/><span>{t(['AP.Polygon','AP.Brush','AP.Fill'][i])}</span></Button>})}
   </div>{s.mode==='brush'&&<div className={styles.brushSize}><Parameter numericEntry label={t('AP.BrushDiameter')} value={s.brushDiameter??64} min={8} max={256} step={1} commandName="brushDiameter"/>{mini('AP.undo','undo',()=>command('undo'),!s.brushed)}</div>}
   {s.mode==='fill'&&<Parameter label={t('AP.FillRadius')} value={s.fillRadius||250} min={50} max={600} step={10} commandName="fillRadius"/>}</div>}
   {s.mode==='road'&&<div data-ap-road-tools><div className={styles.roadModes} role="group" aria-label={t('AP.RoadMode')}>
    {mini('AP.RoadStraight','straight',()=>command('roadShape','straight'),!!s.calculating,!s.roadCurved)}
    {mini('AP.RoadCurve','curve',()=>command('roadShape','curve'),!!s.calculating,!!s.roadCurved)}
    <span className={styles.roadCount}>{t('AP.RoadPendingCount')} {s.pendingRoads||0}</span>
    
    {mini('AP.RoadCancel','close',()=>command('roadCancel'),!!s.calculating)}
   </div><Tooltip tooltip={t('AP.RoadNetworkHint')}><Button className={styles.disclosure} onSelect={()=>{setTab('rules');setNetworkOpen('main')}}><Glyph name="road"/><div className={styles.networkLabel}><small>{t('AP.Network.main')}</small><span>{networkName(s.mainNetwork)}</span></div><b className={styles.networkWidth}>{networkWidth(s.mainNetwork)}</b></Button></Tooltip></div>}
   {!s.nativeActive&&!s.nativeCommitted&&['boundary','edit','fill','road','zone'].includes(s.mode||'')&&<div data-ap-snaps="true" className={styles.snaps} aria-label={t('AP.UI.Snapping')}>{snaps.map(([key,i,glyph])=><Tooltip key={key} tooltip={t('AP.Snap.'+key)}><Button className={styles.snap+' '+(snapOn(i)?styles.selected:'')} aria-label={t('AP.Snap.'+key)} selected={snapOn(i)} aria-pressed={snapOn(i)} onSelect={()=>command('snap',key)}><img className={styles.glyph} src={glyph} alt=""/></Button></Tooltip>)}</div>}
   {((!s.nativeActive&&stage==='boundary'&&(s.points||0)>=3&&!s.boundaryValid)&&statusKey!=='AP.InvalidBoundary')&&<div className={styles.status}>{t('AP.InvalidBoundary')}</div>}
   {stage==='entrance'&&!s.entrances&&!s.nativeActive&&statusKey==='AP.PickEntrance'&&<div className={styles.measure}>{t('AP.Flow.AddEntrance')}</div>}
   {showStatus&&<div role={s.statusError?"alert":"status"} className={styles.status+" "+(s.statusError?styles.statusError:"")}><Glyph name={s.statusError?'warning':'info'}/><span>{t(statusKey).replace('{current}',formatInteger(Math.ceil(s.limit?.current??0))).replace('{maximum}',formatInteger(s.limit?.maximum??0))}</span>{s.statusError?mini(s.diagnosticCopyState===1?'AP.DiagnosticsCopied':s.diagnosticCopyState===-1?'AP.DiagnosticsCopyFailed':'AP.CopyDiagnostics',s.diagnosticCopyState===1?'check':'copy',()=>command('copyDiagnostics')):info('AP.Keys')}{mini(s.diagnosticShareStatus||'AP.ShareDiagnostics',s.diagnosticShareStatus==='AP.ShareSent'?'check':'share',()=>command('shareDiagnostics'),s.diagnosticShareBusy)}{s.canForceDemolition&&mini('AP.ForceDemolish','trash',()=>command('nativeForceDemolition'))}</div>}
   {s.diagnosticShareStatus&&s.diagnosticShareStatus!=='AP.ShareDiagnostics'&&<div role="status" aria-live="polite" className={styles.status}><Glyph name={s.diagnosticShareStatus==='AP.ShareSent'?'check':'info'}/><span>{t(s.diagnosticShareStatus)}</span></div>}
   {s.statusError&&Object.keys(s.layoutReasons||{}).length>0&&<div className={styles.status+' '+styles.reasonList}>
    <div>{t('AP.LayoutReason.Counts')}</div>
    {Object.entries(s.layoutReasons||{}).map(([key,count])=><div className={styles.reasonRow} key={key}><span>{t(key)}</span><b>{formatInteger(count)}</b></div>)}
   </div>}
   {s.entranceClose&&<div role="status" className={styles.measure}>{t('AP.EntranceNearbyAdvisory')}</div>}
   {showHint&&<div role="status" className={styles.measure}>{t(hint)}</div>}
   {(s.nativeActive||s.nativeAuditAvailable)&&visibleNotice(s)&&<div className={styles.nativeReport+" "+(s.statusError?styles.statusError:"")}><div className={styles.nativeNotice}>{t(s.nativeNotice!)}</div></div>}
 </>;
 const rules=<>
   <div className={styles.switchRow}>{check('AP.AutoCalculate',s.autoCalculate!==false,()=>command('autoCalculate'),'AP.AutoCalculateHint',!!s.nativeActive||!!s.nativeCommitted||!!s.pendingRoads)}{s.layoutOutdated&&!s.calculating&&<span className={styles.calculationNeeded}>{t('AP.CalculationNeeded')}</span>}</div>
   <div id="ap-section-rules" className={styles.sectionTitle}><span>{t('AP.UI.Tab.rules')}</span><Button className={styles.detailOpen} onSelect={()=>{setParkingPicker(false);setTab(tab==='rules'?'assets':'rules')}}>{t('AP.MoreRules')}<Glyph name="right"/></Button></div>
   <div className={styles.primarySliders}>{tower?<>{(s.tower?.rules||[]).filter(r=>['BuildingGap','Angle','BuildingBoundary'].includes(r.id)).map(r=><TowerRule key={r.id} rule={r} locked={!!s.nativeActive||!!s.nativeCommitted} label={t('AP.Tower.Rule.'+r.id)}/>)}</>:villa?<>
    <Parameter label={t('AP.Villa.Gap')} value={s.villaGap??0} min={-6} max={6} step={.5} commandName="villaGap"/>
    <Parameter label={t('AP.Villa.RoadOverlap')} value={s.villaRoadOverlap??0} min={0} max={3} step={.1} commandName="villaRoadOverlap"/>
    <Parameter label={t('AP.Villa.MainSpacing')} value={s.villaMainSpacing??120} min={60} max={300} step={10} commandName="villaMainSpacing"/>
    <Parameter label={t('AP.Villa.BoundaryOverflow')} value={s.villaBoundaryOverflow??0} min={0} max={4} step={.1} commandName="villaBoundaryOverflow"/>
    <Parameter label={t('AP.Villa.Boundary')} value={s.villaBoundary??2} min={0} max={12} step={.5} commandName="villaBoundary"/></>:<>
    <Parameter label={t('AP.SlabAngle')} value={s.slabAngle??0} min={0} max={360} step={1} unit="°" commandName="slabAngle"/>
    <Parameter label={t('AP.Option.MainParkingSetback')} value={s.mainSetback??4} min={0} max={20} step={1} commandName="mainSetback"/>
    <Parameter label={t('AP.Option.BoundaryGreenMargin')} value={s.boundaryMargin??4} min={0} max={20} step={1} commandName="boundaryMargin"/>
    <Parameter label={t('AP.Option.MainRoadCurveRadius')} value={s.curveRadius||40} min={8} max={200} step={1} commandName="curveRadius"/></> }</div>
 </>;
 const facets=[
  {id:'size',label:t('AP.FilterSize'),value:plotSize,set:setPlotSize,choices:filterChoices.size},
  {id:'pack',label:t('AP.FilterPack'),value:assetPack,set:setAssetPack,choices:[[':none:',t('AP.NoPack')],...filterChoices.pack]},
  {id:'source',label:t('AP.FilterSource'),value:assetSource,set:setAssetSource,choices:[['pdx','Paradox Mods'],['builtin',t('AP.BuiltinAsset')],['local',t('AP.LocalAsset')]]}
 ];
 const facet=facets.find(f=>f.id===filterOpen);
 const options=facet?[['',t('AP.TreePlacement0')],...facet.choices]:[];
 const fp=Math.min(filterPage,Math.max(0,Math.ceil(options.length/6)-1));
 const assetBrowser=<>
   <div id="ap-section-assets"><div className={styles.sectionTitle}><span>{t('AP.Assets')}</span><b>{t('AP.Flow.Selected').replace('{n}',String(selected.length))}</b></div><div className={styles.searchRow}><Glyph name="search"/><input className={styles.search} value={query} aria-label={t('AP.Search')} placeholder={t('AP.Search')} onChange={e=>setQuery(e.target.value)} onKeyDown={e=>e.stopPropagation()}/>{query&&mini('AP.UI.Clear','close',()=>setQuery(''))}</div>
    <div className={styles.facetRow}>{facets.map(f=><Button key={f.id} aria-label={f.label} aria-expanded={filterOpen===f.id} selected={!!f.value||filterOpen===f.id} onSelect={()=>{setFilterOpen(filterOpen===f.id?'':f.id);setFilterPage(0)}}><span>{f.choices.find(x=>x[0]===f.value)?.[1]||f.label}</span><Glyph name="down"/></Button>)}</div>
    {facet&&<div className={styles.facetBox}><div className={styles.facetOptions}>{options.slice(fp*6,fp*6+6).map(([id,name])=><Button key={id} selected={facet.value===id} onSelect={()=>{facet.set(id);setFilterOpen('')}}><span>{name}</span></Button>)}</div>{options.length>6&&<div className={styles.pages}>{mini('AP.UI.Previous','left',()=>setFilterPage(fp-1),fp===0)}<span>{fp+1} / {Math.ceil(options.length/6)}</span>{mini('AP.UI.Next','right',()=>setFilterPage(fp+1),(fp+1)*6>=options.length)}</div>}</div>}
    <div className={styles.assetFilters}>{check('AP.UI.AllBuildings',all,()=>setAll(!all),'AP.AllBuildings')}{check('AP.UI.SelectedOnly',selectedOnly,()=>setSelectedOnly(!selectedOnly))}</div><Button className={styles.disclosure} aria-label={t('AP.UI.ClearAssets')} disabled={!selected.length} onSelect={()=>command('clearAssets')}><Glyph name="close"/><span>{t('AP.UI.ClearAssets')}</span></Button>
    {villa&&<Button className={styles.disclosure} onSelect={()=>command('villaSelect')}>{t('AP.Villa.Select')}</Button>}
    {!!chosen.length&&<div className={styles.chosenList} data-ap-chosen="">
     {chosen.slice(chosenCurrent*4,chosenCurrent*4+4).map(a=><div key={a.Id} className={styles.chosenRow}>
      <span>{a.Name||a.Id}</span><Button className={styles.chosenRemove} aria-label={t('AP.Villa.Excluded')+' '+(a.Name||a.Id)} onSelect={()=>command('deselect',a.Id)}><Glyph name="close"/></Button>
     </div>)}
     {chosenPages>1&&<div className={styles.pages}>{mini('AP.UI.Previous','left',()=>setChosenPage(chosenCurrent-1),chosenCurrent===0)}<span className={styles.pageNumber}>{chosenCurrent+1} / {chosenPages}</span>{mini('AP.UI.Next','right',()=>setChosenPage(chosenCurrent+1),chosenCurrent+1>=chosenPages)}</div>}
    </div>}
    <div data-ap-assets="true" className={styles.assetList}>{matches.slice(current*assetsPerPage,(current+1)*assetsPerPage).map(a=><Tooltip key={a.Id} tooltip={<div className={styles.tooltipText}><strong>{a.Name||a.Id}</strong><div className={styles.tooltipMeasure}><ValueUnit value={[a.Width,a.Depth]} unit="m"/></div><div className={styles.tooltipMeasure}><ValueUnit value={a.Height.toFixed(1)} unit="m"/></div>{villa&&<div>{t('AP.Villa.Geometry')}: <span className={styles.tooltipMeasure}><ValueUnit value={[(a.GeometryWidth||0).toFixed(1),(a.GeometryDepth||0).toFixed(1)]} unit="m"/></span></div>}<div>{formatInteger(a.Homes)} {t('AP.Homes')}</div></div>}><Button aria-label={a.Name||a.Id} className={styles.asset+' '+(selected.includes(a.Id)?styles.selected:'')} selected={selected.includes(a.Id)} onSelect={()=>command('select',a.Id)}><img className={styles.assetImage} src={a.Icon||icon} alt="" onError={e=>{if(!e.currentTarget.dataset.fallback){e.currentTarget.dataset.fallback='1';e.currentTarget.src=icon;}}}/><span className={styles.assetName}>{a.Name||a.Id}</span><span className={styles.assetSize}><ValueUnit value={[a.Width,a.Depth]} unit="m"/></span>{selected.includes(a.Id)&&<span className={styles.badge}><Glyph name="check"/></span>}</Button></Tooltip>)}</div>
    {!matches.length&&<div className={styles.empty}>{t('AP.UI.NoMatches')}</div>}
    <div className={styles.pages}>{mini('AP.UI.Previous','left',()=>setPage(current-1),current===0)}<span className={styles.pageNumber}><span>{current+1}</span><Glyph name="slash"/><span>{pages}</span></span><span>{matches.length} {t('AP.UI.Results')}</span>{mini('AP.UI.Next','right',()=>setPage(current+1),current+1>=pages)}</div>
    {!!chosen.length&&<Button className={styles.disclosure} aria-expanded={correctionsOpen} onSelect={()=>setCorrectionsOpen(!correctionsOpen)}><Glyph name={correctionsOpen?'down':'right'}/>{t('AP.Corrections')}</Button>}
    {correctionsOpen&&chosen.map(a=><div key={a.Id}><Button className={styles.disclosure} aria-expanded={correction===a.Id} onSelect={()=>setCorrection(correction===a.Id?null:a.Id)}><Glyph name={correction===a.Id?'down':'right'}/><span>{a.Name||a.Id}</span></Button>{correction===a.Id&&<AssetEditor key={a.Id+':'+a.Height+':'+a.Footprint+':'+a.Homes} asset={a} t={t}/>}</div>)}
   </div>
 </>;
 const warnings=<>
    {!!s.parkingAccessFailures&&<div className={styles.warning}><Glyph name="warning"/><span>{t('AP.ParkingAccessIncomplete')} {s.parkingAccessFailures}</span></div>}{!!s.accessFailures&&<div className={styles.warning}><Glyph name="warning"/><span>{t('AP.AccessIncomplete')} {s.accessFailures}</span></div>}
    {!!s.shortfall?.some(v=>v>1)&&<><div className={styles.sectionTitle}>{t('AP.Deficit')}</div><div className={styles.deficitGrid}>{s.shortfall.map((v,k)=>v>1?<div className={styles.deficit} key={k}><span>{t(k===0?'AP.ParkingSpaces':'AP.Kind.'+k)}</span><b>{k===0?formatInteger(Math.ceil(v)):unit(Math.ceil(v))}</b></div>:null)}</div></>} </>;
 const scrollColumn=(children:React.ReactNode)=><div className={styles.workspaceColumn}><Scrollable className={styles.scrollViewport} vertical horizontal={false} trackVisibility="always" smooth={false}><div className={styles.body}>{children}</div></Scrollable></div>;
 const parkingOptions=<>{s.planMode===0&&check('AP.Option.GenerateSurfaceParking',s.generateSurfaceParking!==false,()=>command('surfaceParking'),'AP.Desc.GenerateSurfaceParking',!!s.nativeActive||!!s.nativeCommitted)}{check('AP.ParkingInOpenSpace',!!s.parkingInOpenSpace,()=>command('parkingInOpenSpace'),'AP.ParkingInOpenSpaceHint',s.generateSurfaceParking===false||!!s.nativeActive||!!s.nativeCommitted)}</>;
 return <>{s.mode==='replace'&&s.replacement&&<div dir={t('AP.TextDirection')==='rtl'?'rtl':'ltr'} className={styles.panel+' '+styles.buildingEditor} role="dialog" aria-label={t('AP.BuildingEditor')} style={{left:Math.min(68,Math.max(1,(s.buildingEditor?.x??.35)*100))+'%',top:Math.min(58,Math.max(2,(s.buildingEditor?.y??.35)*100))+'%'}} onMouseEnter={p.enter} onMouseLeave={p.leave} onFocusCapture={p.focus} onBlurCapture={p.blur}>
 <div className={styles.editorTitle}><strong>{t('AP.BuildingEditor')}</strong>{mini('AP.UI.Close','close',()=>command('dismissBuilding'))}</div>
 <Parameter key={s.buildingEditor?.index} label={t('AP.RotateOne')} value={s.buildingEditor?.angle??0} min={0} max={360} step={1} baseline={0} unit="°" commandName="rotateBuilding" prefix={String(s.buildingEditor?.index)+'|'} disabled={loading.locked||s.buildingEditor?.index==null}/>
 {!villa&&!tower&&<div className={styles.editorAssets}>{chosen.map(a=><Button key={a.Id} aria-label={a.Name||a.Id} selected={s.replacement===a.Id} className={styles.asset+' '+(s.replacement===a.Id?styles.selected:'')} disabled={loading.locked} onSelect={()=>command('replaceAsset',a.Id)}><img className={styles.assetImage} src={a.Icon||icon} alt=""/><span className={styles.assetName}>{a.Name||a.Id}</span><span className={styles.assetSize}><ValueUnit value={[a.Width,a.Depth]} unit="m"/></span></Button>)}</div>}
 {(s.statusError||s.canForceBuilding)&&<div role="status" className={styles.editorStatus}><span>{t(s.status||'AP.ChooseReplacement')}</span>{s.canForceBuilding&&<Button className={styles.forceChip} disabled={loading.locked} onSelect={()=>command('forceBuilding')}>{t('AP.ForceBuilding')}</Button>}</div>}
 </div>}<PanelDismiss close={()=>{if(!loading.locked){if(tab!=='assets')setTab('assets');else command(s.landscape?.open?'landscapeClose':'close')}}}/><div ref={p.shell} dir={t('AP.TextDirection')==='rtl'?'rtl':'ltr'} data-ap-panel="true" role="region" aria-label="Apartment Plan" className={styles.panel+' '+((!p.collapsed||loading.locked)?styles.expanded:'')+' '+(p.layout&1?styles.wide:'')} style={p.position?{left:p.position.x,top:p.position.y,right:'auto'}:undefined} onMouseEnter={p.enter} onMouseLeave={p.leave} onFocusCapture={p.focus} onBlurCapture={p.blur} {...loading.events}>
  <div className={styles.header} onMouseDown={p.start}><strong>Apartment Plan</strong><div className={styles.headerActions}>{mini('AP.SavedPlans','list',()=>setTab(tab==='saved'?'assets':'saved'),false,tab==='saved')}{mini('AP.Landscape','park',()=>command(s.landscape?.open?'landscapeClose':'landscapeOpen'),false,!!s.landscape?.open)}{mini('AP.UI.Wide','layout',()=>p.setLayout(p.layout^1),false,!!(p.layout&1))}{mini(p.collapsed?'AP.UI.Expand':'AP.UI.Collapse',p.collapsed?'down':'up',()=>p.setCollapsed(!p.collapsed))}{mini('AP.UI.Close','close',()=>command('close'))}</div></div>
  {!p.collapsed&&<div className={styles.metrics}><Tooltip tooltip={t('AP.PopulationHint')+' '+(s.householdAverage||0).toFixed(2)}><div><span>{t('AP.Population')}</span><strong>{!s.hasDraft?'—':s.population==null?t('AP.NoPopulationData'):formatInteger(s.population)}</strong></div></Tooltip><div><span>{t('AP.Far')}</span><strong>{s.hasDraft?unit(s.far||0,'percent'):'—'}</strong></div><div><span>{t('AP.Homes')}</span><strong>{s.hasDraft?formatInteger(s.homes||0):'—'}</strong></div></div>}
  {(!p.collapsed||loading.locked)&&(p.layout&1
   ? <div className={styles.workspace}>
      {scrollColumn(<>{workflow}{rules}{warnings}</>)}
      {scrollColumn(assetBrowser)}
     </div>
   : <Scrollable className={styles.scrollViewport} vertical horizontal={false} trackVisibility="always" smooth={false}><div className={styles.body}>{workflow}<div className={styles.content}>{rules}{assetBrowser}{warnings}</div></div></Scrollable>)}
 <Loading s={s} loading={loading} t={t}/>
 </div>{!p.collapsed&&!loading.locked&&(tab==='rules'||tab==='saved')&&<div ref={sideRef} dir={t('AP.TextDirection')==='rtl'?'rtl':'ltr'} data-ap-panel="side" className={styles.panel+' '+styles.auxPanel} onMouseEnter={p.enter} onMouseLeave={p.leave} onFocusCapture={p.focus} onBlurCapture={p.blur}>
 <div ref={sideHeader} className={styles.header}><strong>{t(tab==='rules'?'AP.MoreRules':'AP.SavedPlans')}</strong>{tab==='rules'&&<Button className={styles.resetRules} disabled={!!s.nativeActive||!!s.nativeCommitted} onSelect={()=>command('resetDetailRules',String(s.planMode??0))}>{t('AP.ResetDetailRules')}</Button>}{mini('AP.UI.Close','close',()=>setTab('assets'))}</div><div ref={sideViewport} className={styles.auxViewport}><Scrollable className={styles.scrollViewport} vertical horizontal={false} trackVisibility="always" smooth={false}><div ref={sideBody} className={styles.body}>
   {tab==='rules'&&tower&&<TowerControls key={String(parkingPicker)} parkingPicker={parkingPicker} s={s} assets={assets} parkingOptions={parkingOptions}/>}
   {tab==='rules'&&!tower&&<>
    <DetailGroup s={s} id="AP.Detail.Parking">
    {parkingOptions}
    {!villa&&<>
    <Parameter label={`${t('AP.Option.ParkingLineOverlap')} (${(s.parkingPitch??2.85).toFixed(2)}\u00a0m)`} value={s.lineOverlap??.15} min={0} max={.3} step={.01} commandName="lineOverlap"/>
    {check('AP.Option.ParkingGreenIslands',!!s.parkingGreen,()=>command('parkingGreen'),'AP.Desc.ParkingGreenIslands')}
    {!!s.parkingGreen&&<Parameter label={t('AP.Option.ParkingIslandWidth')} value={s.parkingGreenWidth??3} min={0} max={6} step={1} commandName="parkingGreenWidth"/>}
    </>}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Networks">
   {(villa?[['main',s.mainNetwork],['aisle',s.aisleNetwork]]:[['main',s.mainNetwork],['aisle',s.aisleNetwork],['pedestrian',s.walkNetwork]]).map(([role,id])=>{
    const isOpen=networkOpen===role;
    const choices=isOpen?networkChoices(role):[];
    const pageCount=Math.max(1,Math.ceil(choices.length/8));
    const currentPage=Math.min(networkPage,pageCount-1);
    return <div key={role}>
     <Button className={styles.disclosure} aria-expanded={isOpen} onSelect={()=>setNetworkOpen(isOpen?'':role||'')}>
      <Glyph name={isOpen?'down':'right'}/><div className={styles.networkLabel}><small>{t('AP.Network.'+role)}</small><span>{networkName(id)}</span></div>
      <b className={styles.networkWidth}>{networkWidth(id)}</b>
     </Button>
     {isOpen&&<div className={styles.networkList} data-ap-network-list={role}>
      <div className={styles.searchRow}><Glyph name="search"/><input className={styles.search} value={networkQuery} aria-label={t('AP.SearchRoads')} placeholder={t('AP.SearchRoads')} onChange={e=>setNetworkQuery(e.target.value)} onKeyDown={e=>e.stopPropagation()}/></div>
      <div className={styles.switchRow}>{check('AP.Network.RoadBuilderOnly',networkFilter==='roadBuilder',()=>setNetworkFilter(networkFilter==='roadBuilder'?'all':'roadBuilder'))}{check('AP.Network.BuiltinOnly',networkFilter==='builtin',()=>setNetworkFilter(networkFilter==='builtin'?'all':'builtin'))}</div>
      {choices.length>0?<><div className={styles.pages} data-ap-network-pages="">
       {mini('AP.UI.Previous','left',()=>setNetworkPage(currentPage-1),currentPage===0)}
       <span className={styles.pageNumber} aria-live="polite">{currentPage+1} / {pageCount}</span>
       {mini('AP.UI.Next','right',()=>setNetworkPage(currentPage+1),currentPage+1>=pageCount)}
      </div>
      <div className={styles.networkGrid} data-ap-network-grid="">
       {[0,1].map(row=><div className={styles.networkRow} key={row}>
        {[0,1,2,3].map(column=>{
         const n=choices[currentPage*8+row*4+column];
         if(!n)return <div key={column} className={styles.networkCell} aria-hidden="true"/>;
         const name=networkName(n.Id);
         return <div key={column} className={styles.networkCell}><Tooltip tooltip={name+(n.RoadBuilder?' · Road Builder':'')}>
          <Button aria-label={name} className={styles.asset+' '+(id===n.Id?styles.selected:'')} selected={id===n.Id} disabled={s.nativeActive} onSelect={()=>command('network',role+'|'+n.Id)}>
           <img className={styles.assetImage} src={n.Icon||glyphs.road} alt="" onError={e=>{if(!e.currentTarget.dataset.fallback){e.currentTarget.dataset.fallback='1';e.currentTarget.src=glyphs.road;}}}/>
           <span className={styles.assetName}>{name}</span>
           <span className={styles.assetSize}>{roadWidthLabel(n.Width,t('AP.Network.NotReady'))}{n.RoadBuilder?' · RB':''}</span>
           {id===n.Id&&<span className={styles.badge}><Glyph name="check"/></span>}
          </Button>
         </Tooltip></div>;
        })}
       </div>)}
      </div></>:<div className={styles.empty}>{t('AP.Network.Empty')}</div>}
     </div>}
    </div>;
   })}
    </DetailGroup>
   {villa?<>
    <DetailGroup s={s} id="AP.Villa.Rules">
    {check('AP.Villa.CentralRoad',s.villaCentralRoad!==false,()=>command('villaCentralRoad'))}
    {s.villaExistingRoadsOnly&&<div>{t('AP.Villa.ExistingRoads')} · <span className={styles.inlineMeasure}>{Math.round(s.villaRoadDensity||0)}{"\u00a0m/ha"}</span></div>}
    {check('AP.Villa.FollowBoundary',s.villaFollowBoundary!==false,()=>command('villaFollowBoundary'))}
    <Parameter label={t('AP.Villa.Rows')} value={s.villaRows??2} min={1} max={2} step={1} commandName="villaRows" unit=""/>
    <Parameter label={t('AP.Villa.MaxBuildings')} value={s.villaMaxBuildings??500} min={10} max={1000} step={10} commandName="villaMaxBuildings" unit=""/>
    </DetailGroup>
    <DetailGroup s={s} id="AP.Villa.Connection">
    <Parameter label={t('AP.Villa.ConnectionDistance')} value={s.villaConnectionDistance??4} min={1} max={8} step={.5} commandName="villaConnectionDistance"/>
    <Button className={styles.disclosure} onSelect={()=>command('villaDetect')}>{t('AP.Villa.Detect')}</Button>
    {(s.villaConnections||[]).map((c,i)=><Button key={i} className={styles.disclosure+' '+(!c.Disabled?styles.selected:'')} selected={!c.Disabled} onSelect={()=>command('villaToggle',String(i))}><div className={styles.connectionLabel}>{`${t(c.Junction?'AP.Villa.Junction':'AP.Villa.Connection')} ${i+1} · ${t('AP.Villa.Side')} ${c.Side+1}`}</div><b className={styles.connectionState}>{t(c.Disabled?'AP.Villa.Excluded':'AP.Villa.Enabled')}</b></Button>)}
    </DetailGroup>
   </>:<>
    <DetailGroup s={s} id="AP.Detail.Buildings" extra={info('AP.UI.OptionsHint')}>
    <div className={styles.ruleChecks} data-ap-rule-checks>{check('AP.UI.BuildingRoad',!!s.requireBuildingRoad,()=>command('buildingRoad'),'AP.BuildingRoadScope',true)}</div>
    <div className={styles.patternChoices} role="group" aria-label={t('AP.BuildingPattern')}>{['grid','barsHorizontal','barsVertical','barsMixed'].map((glyph,i)=><Tooltip key={i} tooltip={t('AP.BuildingPatternHint')}><Button selected={(s.buildingPattern||0)===i} className={styles.tool+' '+((s.buildingPattern||0)===i?styles.selected:'')} disabled={!!s.nativeActive||!!s.nativeCommitted} onSelect={()=>command('buildingPattern',String(i))}><Glyph name={glyph}/><span>{t('AP.BuildingPattern.'+i)}</span></Button></Tooltip>)}</div>
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Roads">
    <Tooltip tooltip={t("AP.Desc.MainRoadCornerMode")}><Button className={styles.disclosure} onSelect={()=>command("cornerMode")}><Glyph name="angle"/><span>{`${t("AP.Option.MainRoadCornerMode")}: ${t("AP.CornerMode."+(s.cornerMode||0))}`}</span></Button></Tooltip>
    {check('AP.AllowMainTJunctions',s.mainTJunctions!==false,()=>command('mainTJunctions'),'AP.AllowMainTJunctionsHint',!!s.nativeActive||!!s.nativeCommitted)}
    <Parameter label={t('AP.Option.MainRoadCurveLengthPercent')} value={s.curveLength??50} min={25} max={100} step={5} commandName="curveLength" unit="percent"/>
    <Parameter label={t('AP.EntryLength')} value={s.entrance||15} min={3} max={99} step={1} commandName="entranceLength"/>
    </DetailGroup>
   </>}
    <DetailGroup s={s} id="AP.Detail.Surfaces">
    <div className={styles.switchRow}>
    {check('AP.GrassSurfaces',s.grassSurfaces===true,()=>command('grassSurfaces'),'AP.GrassSurfacesHint',!!s.nativeCommitted)}
    {check(villa?'AP.Villa.TileLots':'AP.TileLots',s.lotTiles!==false,()=>command('lotTiles'),villa?'AP.Villa.TileLotsHint':'AP.TileLotsHint',!!s.nativeCommitted)}
    </div>
    <Parameter label={t('AP.SurfaceRadius')} value={s.surfaceRadius??2} min={0} max={4} step={.5} commandName="surfaceRadius"/>
    {villa&&<Button className={styles.disclosure} onSelect={()=>command('landscapeOpen')}>{t('AP.Landscape')}</Button>}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Zones" extra={<div className={styles.zoneCounts}><b>{s.zones||0}</b><span>{t('AP.Entrances')}</span><b>{s.entrances||0}</b></div>}>
    <div className={styles.zoneTools}>{[3,5,4].map((k,i)=><Tooltip key={k} tooltip={t('AP.Zone.'+k)}><Button className={styles.zone} selected={s.mode==='zone'} disabled={(s.points||0)<3} onSelect={()=>command('zone',String(k))}><Glyph name={['play','exclude','park'][i]}/><span>{t('AP.Zone.'+k)}</span></Button></Tooltip>)}{mini('AP.RemoveZone','undo',()=>command('removeZone'),!s.zones)}</div>
    </DetailGroup>

   </>}
   {tab==='saved'&&<><div className={styles.sectionTitle}><span>{t('AP.SavedPlans')}</span>{mini('AP.DeleteAllPlans','trash',()=>command('deleteAllPlans'),!s.canDeleteAllPlans)}{info('AP.SaveHint')}</div>{!(s.saved||[]).length&&<div className={styles.empty}>{t('AP.UI.NoSaved')}</div>}{(s.saved||[]).map(v=><div key={v.id} className={styles.savedRow}><Tooltip tooltip={t('AP.InspectPlan')}><Button className={styles.disclosure} onSelect={()=>command('inspectListedPlan',String(v.id))}><Glyph name="library"/><span>{v.name||t('AP.UI.Plan')+' '+v.id}</span><Glyph name="right"/></Button></Tooltip><Tooltip tooltip={t('AP.DeletePlanHint')}><Button className={styles.deletePlan} aria-label={t('AP.DeleteEditingPlan')} disabled={!v.canDelete} onSelect={()=>command('confirmDelete',String(v.id))}><Glyph name="trash"/></Button></Tooltip></div>)}</>}
 </div></Scrollable></div></div>}</>;
}
const diagramDefaults:Record<string,number>= {slabAngle:0,brushDiameter:64,fillRadius:250,villaGap:0,villaRoadOverlap:0,villaBoundaryOverflow:0,villaMainSpacing:120,villaBoundary:2,mainSetback:4,boundaryMargin:4,curveRadius:40,villaRows:2,villaMaxBuildings:500,villaConnectionDistance:4,curveLength:50,lineOverlap:.15,parkingGreenWidth:3,surfaceRadius:2,entranceLength:15,landscapeDensity:12};
const diagramExamples:Record<string,number>={brushDiameter:128,Angle:90,Height:60,Homes:200,entranceLength:45,curveRadius:100,FacilityDepth:40,FacilityWidth:48};
function DimensionDiagram({kind,label,example,reference,unit}:{kind:string;label:string;example:number;reference:number;unit:string}){
 const {translate}=useLocalization();
 const [progress,setProgress]=React.useState(0);
 React.useEffect(()=>{
  // Sleep at each endpoint. Only a mounted tooltip schedules drawing work.
  let timer:number,active=true;
  const reduced=typeof window.matchMedia==='function'&&window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  function move(forward:boolean){
   const start=Date.now();
   function frame(){
    if(!active)return;
    const t=reduced?1:Math.min(1,Math.max(0,(Date.now()-start)/960));
    const eased=t*t*(3-2*t);
    setProgress(forward?eased:1-eased);
    timer=window.setTimeout(t===1?()=>move(!forward):frame,t===1?(reduced?2200:1050):40);
   }
   frame();
  }
  setProgress(0);
  timer=window.setTimeout(()=>move(true),reduced?2200:650);
  return ()=>{active=false;window.clearTimeout(timer)};
 },[kind,reference,example]);
 const radius=['curveRadius','surfaceRadius','RoadRadius','WalkRadius'].includes(kind);
 const value=reference+(example-reference)*progress;
 return <div className={styles.diagram}>
  <strong>{label}</strong>
  {detailScene(kind,value,reference,example)}
  <div className={styles.diagramTrack}><i style={{left:(progress*100)+'%'}}/></div>
  <div className={styles.diagramValues}>{[reference,example].map((v,i)=>
   <span key={i} className={styles.diagramCaption} style={{color:(progress>=.5)===(i===1)?'#61eedc':'#afc1cf'}}>{`${i?translate('AP.DiagramExample','Example'):['Height','Footprint','Homes'].includes(kind)?translate('AP.DiagramReference','Reference'):translate('AP.DiagramDefault','Default')} · ${radius?'R\u00a0':''}${v}${unit==='percent'?'%':unit?'\u00a0'+unit:''}`}</span>
  )}</div>
 </div>;
}
function NumericControl({label,text,setText,min,max,step=1,commit,unit="",disabled=false,diagram,baseline,hideValue=false}:{hideValue?:boolean;diagram:string;baseline:number;label:string;text:string;setText:(v:string)=>void;min:number;max:number;step?:number;commit:(v:string)=>void;unit?:string;disabled?:boolean}){
 const track=React.useRef<HTMLDivElement>(null),latest=React.useRef(text),[dragging,drag]=React.useState(false);
 const change=(v:string)=>{latest.current=v;setText(v)};
 const at=(x:number)=>{const r=track.current?.getBoundingClientRect();if(!r||!r.width)return;const n=Math.min(max,Math.max(min,min+Math.round((Math.min(1,Math.max(0,(x-r.left)/r.width))*(max-min))/step)*step));change(String(Number(n.toFixed(4))))};
 React.useEffect(()=>{if(!dragging)return;if(disabled){drag(false);return;}const move=(e:MouseEvent)=>at(e.clientX),up=()=>{drag(false);commit(latest.current)};window.addEventListener('mousemove',move);window.addEventListener('mouseup',up);return()=>{window.removeEventListener('mousemove',move);window.removeEventListener('mouseup',up)}},[dragging,min,max,step,disabled]);
 const n=Number(text),pct=100*Math.min(1,Math.max(0,((Number.isFinite(n)?n:min)-min)/(max-min)));
 const control=<div className={styles.oneSlider} data-ap-numeric=""><div ref={track} className={styles.rowTrack} role="slider" aria-disabled={disabled} tabIndex={disabled?-1:0} aria-label={label} aria-valuemin={min} aria-valuemax={max} aria-valuenow={Number.isFinite(n)?n:min} onMouseDown={e=>{if(disabled||e.button!==0)return;e.preventDefault();e.stopPropagation();if(hideValue||unit==='°')e.currentTarget.focus();at(e.clientX);drag(true)}} onKeyDown={e=>{e.stopPropagation();if(disabled)return;if(['ArrowLeft','ArrowRight','Home','End'].includes(e.key)){e.preventDefault();const v=String(Number((e.key==='Home'?min:e.key==='End'?max:Math.min(max,Math.max(min,(Number.isFinite(Number(text))?Number(text):min)+(e.key==='ArrowLeft'?-step:step)))).toFixed(4)));change(v);commit(v)}}}><div className={styles.rowFill} style={{width:pct+'%'}}/><i className={styles.rowMarker} style={{left:pct+'%'}}/><span className={styles.rowLabel}>{unit?label.replace(/\s*\((m|%|°)\)$/, ''):label}</span>{!hideValue&&<b className={styles.rowValue}>{unit?<ValueUnit value={text} unit={unit==='percent'?'%':unit}/>:text}</b>}</div></div>;

 return <Tooltip tooltip={<DimensionDiagram kind={diagram} label={label} reference={baseline} example={diagramExamples[diagram]??(max-baseline>=baseline-min?max:min)} unit={unit}/>}>{control}</Tooltip>;
}
function Parameter({label,value,min,max,step,commandName,unit="m",disabled=false,numericEntry=false,prefix='',baseline=diagramDefaults[commandName]}:{prefix?:string;numericEntry?:boolean;baseline?:number;label:string;value:number;min:number;max:number;step:number;commandName:string;unit?:string;disabled?:boolean}){
 const [text,setText]=React.useState(String(value));React.useEffect(()=>setText(String(value)),[value]);
 const commit=(raw:string)=>{const n=Number(raw);if(raw.trim()&&Number.isFinite(n)&&n>=min&&n<=max&&n!==value)command(commandName,prefix+String(n));else setText(String(value));};
 const slider=<NumericControl diagram={unit==='°'?'Angle':commandName} baseline={baseline} hideValue={numericEntry} {...{label,text,setText,min,max,step,commit,unit,disabled}}/>;
 return numericEntry?<>{slider}<NumberEntry {...{label,text,min,max,step,unit,disabled}} commit={v=>{setText(v);commit(v)}}/></>:slider;
}
function NumberEntry({label,text,min,max,step,unit,disabled,commit}:{label:string;text:string;min:number;max:number;step:number;unit:string;disabled:boolean;commit:(s:string)=>void}){
 const [draft,edit]=React.useState<string|null>(null);
 const cancelled=React.useRef(false);
 const finish=()=>{
  if(!cancelled.current&&draft!==null&&draft.trim()&&Number.isFinite(Number(draft))){
   const snapped=min+Math.round((Number(draft)-min)/step)*step;
   commit(String(Math.max(min,Math.min(max,snapped))));
  }
  cancelled.current=false;edit(null);
 };
 return <UnitControls className={styles.numberEntry}><input type="number" inputMode="numeric" aria-label={label} min={min} max={max} step={step} disabled={disabled} value={draft??text}
  onFocus={e=>e.currentTarget.select?.()} onChange={e=>edit(e.currentTarget.value)} onBlur={finish}
  onKeyDown={e=>{e.stopPropagation();if(e.key==='Escape'||e.key==='Enter'){e.preventDefault();cancelled.current=e.key==='Escape';e.currentTarget.blur();}}}/><ValueUnit value="" unit={unit}/></UnitControls>;
}
function LandscapePanel(){
 React.useLayoutEffect(()=>{const node=document.querySelector('[data-ap-landscape]'); window.csPanelLayoutV1.add(node); window.csPanelLayoutV1.moved(node);});
 const s=useStateData(),v=s.landscape;const {translate}=useLocalization();const t=(k:string)=>translate(k,(en as Record<string,string>)[k]||k)||k;
 const p=usePanelPlacement(!!v?.open,'ApartmentPlan.landscapePanel');const loading=useLoading(s);
 const [query,setQuery]=React.useState(''),[page,setPage]=React.useState(0);
 const items=(v?.trees||[]).map(a=>({...a,Name:assetName(a,translate)})).filter(a=>assetMatches(a,query));
 const pages=Math.max(1,Math.ceil(items.length/8)),current=Math.min(page,pages-1);React.useEffect(()=>setPage(0),[query]);
 if(!v?.open)return null;
 const busy=!!s.calculating||!!s.nativeCommitted||!!s.nativeDemolition||!!v.locked;
 const toggle=(label:string,on:boolean,run:()=>void,disabled=false,allowBusy=false)=><Switch label={t(label)} on={on} run={run} disabled={disabled||busy&&!allowBusy}/>;
 return <><div ref={p.shell} className={styles.panel+' '+styles.landscape} dir={t('AP.TextDirection')==='rtl'?'rtl':'ltr'} data-ap-landscape="true" style={p.position?{left:p.position.x,top:p.position.y,right:'auto'}:undefined} onMouseEnter={p.enter} onMouseLeave={p.leave} onFocusCapture={p.focus} onBlurCapture={p.blur} {...loading.events}>
  <div className={styles.header} onMouseDown={p.start}><Glyph name="park"/><strong>{t('AP.Landscape')}</strong><Tooltip tooltip={t('AP.UI.Close')}><Button className={styles.small} aria-label={t('AP.UI.Close')} onSelect={()=>command('landscapeClose')}><Glyph name="close"/></Button></Tooltip></div>
  <Scrollable className={styles.scrollViewport} vertical horizontal={false} trackVisibility="always" smooth={false}><div className={styles.body}>
   <div className={styles.switchRow}><Tooltip tooltip={t('AP.TreesHint')}>{toggle('AP.PlantTrees',v.enabled,()=>command('landscapeTrees'))}</Tooltip><Tooltip tooltip={t(v.grassAvailable?'AP.GrassHint':'AP.GrassMissing')}>{toggle('AP.GrassAuto',v.grass,()=>command('landscapeGrass'),!v.grassAvailable,true)}</Tooltip></div>
   <fieldset disabled={busy} className={styles.landscapeSettings}>
    <Tooltip tooltip={t('AP.TreePlacementHint')}><div className={styles.treePlacement}>{[0,1,2].map(i=><Button key={i} className={styles.tool+' '+((v.placement||0)===i?styles.selected:'')} selected={(v.placement||0)===i} disabled={busy} onSelect={()=>command('landscapePlacement',String(i))}><span>{t('AP.TreePlacement'+i)}</span></Button>)}</div></Tooltip>
    <Parameter label={t('AP.TreeDensity')} value={v.density} min={0} max={60} step={1} commandName="landscapeDensity" baseline={s.planMode===1?30:12} disabled={busy} unit={t('AP.TreeDensityUnit')}/>
    <div className={styles.sectionTitle}><span>{t('AP.TreeAges')}</span><span>{t('AP.PlannedTrees')} {formatInteger(v.count??0)}</span></div><div className={styles.treeAges}>{[0,1,2,3].map(i=><Tooltip key={i} tooltip={t('AP.TreeAge'+i)}><Button className={styles.treeAge+' '+(v.ages&(1<<i)?styles.selected:'')} role="checkbox" aria-label={t('AP.TreeAge'+i)} aria-checked={!!(v.ages&(1<<i))} selected={!!(v.ages&(1<<i))} disabled={busy} onSelect={()=>command('landscapeAge',String(i))}><Glyph name={'treeAge'+i}/></Button></Tooltip>)}</div>
    <div className={styles.sectionTitle}><span>{t('AP.TreeSpecies')}</span><b>{v.selected.length}</b><Tooltip tooltip={t('AP.RandomTrees')}><Button className={styles.small} aria-label={t('AP.RandomTrees')} disabled={busy} onSelect={()=>command('landscapeRandom')}><Glyph name="refresh"/></Button></Tooltip></div>
    <div className={styles.searchRow}><Glyph name="search"/><input className={styles.search} aria-label={t('AP.SearchTrees')} placeholder={t('AP.SearchTrees')} value={query} onChange={e=>setQuery(e.target.value)} onKeyDown={e=>e.stopPropagation()}/></div>
    <div className={styles.assetList}>{items.slice(current*8,current*8+8).map(a=><Tooltip key={a.Id} tooltip={a.Name}><Button className={styles.asset+' '+(v.selected.includes(a.Id)?styles.selected:'')} aria-label={a.Name} aria-pressed={v.selected.includes(a.Id)} selected={v.selected.includes(a.Id)} disabled={busy} onSelect={()=>command('landscapeSpecies',a.Id)}><img className={styles.assetImage} src={a.Icon||glyphs.park} alt="" onError={e=>{if(!e.currentTarget.dataset.fallback){e.currentTarget.dataset.fallback='1';e.currentTarget.src=glyphs.park;}}}/><span className={styles.assetName}>{a.Name}</span>{v.selected.includes(a.Id)&&<span className={styles.badge}><Glyph name="check"/></span>}</Button></Tooltip>)}</div>
    {!items.length&&<div className={styles.empty}>{t('AP.UI.NoMatches')}</div>}
    <div className={styles.pages}><Button className={styles.small} aria-label={t('AP.UI.Previous')} disabled={!current} onSelect={()=>setPage(current-1)}><Glyph name="left"/></Button><span className={styles.pageNumber}><span>{current+1}</span><Glyph name="slash"/><span>{pages}</span></span><Button className={styles.small} aria-label={t('AP.UI.Next')} disabled={current+1>=pages} onSelect={()=>setPage(current+1)}><Glyph name="right"/></Button></div>
   </fieldset>
   {!v.grassAvailable&&<div className={styles.warning}>{t('AP.GrassMissing')}</div>}
   {v.grassStatus&&<div className={styles.status}>{t(v.grassStatus)}</div>}
  </div></Scrollable>
 <Loading s={s} loading={loading} t={t}/></div></>;
}
function Inspector(){
 const s=useStateData(),v=s.inspector;
 const {translate}=useLocalization();
 const t=(k:string)=>translate(k,(en as Record<string,string>)[k]||k)||k;
 const loading=useLoading(s);
 React.useEffect(()=>()=>trigger('ApartmentPlan','focus',false),[v?.id]);
 if(!v)return null;

 // Resolve the same shell and read-only title styling used by SelectedInfoPanel.
 // Its entity-bound TitleSection would rename the game's selected entity.
 const NativePanel=getModule('game-ui/common/panel/panel.tsx','Panel');
 const TitleBar=getModule('game-ui/common/panel/panel-title-bar.tsx','PanelTitleBar');
 const theme=getModule('game-ui/game/themes/selected-info-panel.module.scss','classes');
 const layout=getModule('game-ui/game/components/selected-info-panel/selected-info-panel.module.scss','classes');
 const Navigation=getModule('game-ui/common/focus/auto-navigation-scope.tsx','AutoNavigationScope');
 const actionTheme=getModule('game-ui/game/components/selected-info-panel/shared-components/primary-button/section-primary-button.module.scss','classes');
 const title=getModule('game-ui/game/components/selected-info-panel/shared-components/text-input/text-input.module.scss','classes');
 const close=()=>{if(!loading.locked)command('closeInspector')};
 const hud=getModule('game-ui/game/components/game-main-screen.module.scss','classes');
 const header=<TitleBar icon={icon}><span className={title.label+" "+styles.inspectorTitle}>{v.name||t('AP.UI.Plan')+' '+v.id}</span></TitleBar>;
 const rows=[
  ['AP.BuildingCount',v.buildings,null],
  ['AP.ParkingSpaces',v.built?(v.parkingCapacity??v.parking):v.parking,v.built?v.parked:null],
  ['AP.Homes',v.built?(v.homeCapacity??v.homes):v.homes,v.built?v.occupiedHomes:null]
 ] as const;

 return <><PanelDismiss close={close}/><div dir={t('AP.TextDirection')==='rtl'?'rtl':'ltr'} className={hud.infoLayout+' '+styles.inspectorDock}>
  <NativePanel theme={theme} className={layout.selectedInfoPanel} header={header} onClose={close} showCloseHint="Close"
   data-ap-inspector="true" onMouseEnter={()=>trigger('ApartmentPlan','focus',true)} onMouseLeave={()=>trigger('ApartmentPlan','focus',false)} {...loading.events}>
   <Navigation><Scrollable className={layout.scrollable} vertical horizontal={false}>
    <PanelSection>
     {rows.map(([label,total,used])=>{
      const count=(used!=null?formatInteger(used)+'/':'')+(total!=null?formatInteger(total):t('AP.Unknown'));
      const rate=v.built&&label!=='AP.BuildingCount'?<> (<ValueUnit value={used!=null&&total!=null&&total>0?(100*used/total).toFixed(1):"--.-"} unit="%"/>)</>:null;
      return <PanelSectionRow key={label} left={t(label)} right={<span className={styles.inlineMeasure}>{count}{rate}</span>} noShrinkRight/>;
     })}
    </PanelSection>
    <PanelSection disableFocus>
     <div className={styles.compoundActions}>
      <Tooltip tooltip={t(v.built?'AP.EditCompoundHint':'AP.EditPlanHint')}><Button theme={actionTheme} className={styles.compoundAction} disabled={!v.editable} onSelect={()=>command('editSaved')}><Glyph name="edit"/><span>{t(v.built?'AP.EditCompound':'AP.EditPlan')}</span></Button></Tooltip>
      {v.built?<Button theme={actionTheme} className={styles.compoundAction} disabled={v.listed} onSelect={()=>command('savePlacedPlan',String(v.id))}><Glyph name={v.listed?'check':'save'}/><span>{t(v.listed?'AP.PlanInLibrary':'AP.SavePlacedPlan')}</span></Button>:
       <Tooltip tooltip={t(v.legacy?'AP.LegacyBuild':'AP.BuildSavedHint')}><Button theme={actionTheme} className={styles.compoundAction} onSelect={()=>command('buildSaved')}><Glyph name="building"/><span>{t('AP.BuildSaved')}</span></Button></Tooltip>}
     </div>
     {v.built&&<Button theme={actionTheme} className={styles.releaseCompound} onSelect={()=>command('releaseCompound',String(v.id))}>{t('AP.ReleaseCompound')}</Button>}
     {v.built&&<Tooltip tooltip={t(v.owned?'AP.DemolishHint':'AP.NoOwnership')}><Button theme={actionTheme} className={styles.compoundDemolish} disabled={!v.owned} onSelect={()=>command('demolishSaved')}><Glyph name="trash"/><span>{t('AP.Demolish')}</span></Button></Tooltip>}
     {v.legacy&&<Tooltip tooltip={t('AP.LegacyEdit')}><div className={styles.status}><Glyph name="info"/><span>{t('AP.LegacyPlan')}</span></div></Tooltip>}
     {v.built&&s.nativeAuditAvailable&&visibleNotice(s)&&<div className={styles.status+' '+(s.statusError?styles.statusError:'')}>{t(s.nativeNotice!)}</div>}
     {v.built&&!v.listed&&s.status==='AP.LimitSavedPlans'&&<div className={styles.status+' '+styles.statusError} role="alert">{t('AP.LimitSavedPlans').replace('{maximum}',formatInteger(s.limit?.maximum??256))}</div>}
    </PanelSection>
   </Scrollable></Navigation>
   <Loading s={s} loading={loading} t={t}/>
  </NativePanel>
 </div></>;
}

function AssetEditor({asset:a,t}:{asset:Asset;t:(key:string)=>string}){
 const [height,H]=React.useState(String(a.Height)),[foot,F]=React.useState(String(a.Footprint)),[homes,N]=React.useState(String(a.Homes));
 const h=Number(height),f=Number(foot),n=Number(homes),valid=!!height.trim()&&!!foot.trim()&&!!homes.trim()&&Number.isFinite(h)&&h>=1&&h<=1000&&Number.isFinite(f)&&f>=0&&f<=a.Width*a.Depth&&Number.isInteger(n)&&n>=0&&n<=10000;
 return <div className={styles.edit}><div className={styles.assetNumbers}>{[[t('AP.Height'),height,H],[t('AP.Footprint'),foot,F],[t('AP.Homes'),homes,N]].map(([label,value,set],i)=><NumericControl key={i} diagram={['Height','Footprint','Homes'][i]} baseline={[30,Math.round(a.Width*a.Depth*.5),100][i]} unit={['m','m²',''][i]} label={label as string} text={value as string} setText={set as (v:string)=>void} min={i===0?1:0} max={i===0?1000:i===1?a.Width*a.Depth:10000} step={i===2?1:.1} commit={()=>{}}/>)}</div>{!valid&&<div className={styles.warning}>{t('AP.InvalidAsset')}</div>}<Tooltip tooltip={t('AP.InvalidAsset')}><Button className={styles.apply} disabled={!valid} onSelect={()=>command('asset',JSON.stringify({Id:a.Id,Height:h,Footprint:f,Homes:n}))}><Glyph name="check"/><span>{t('AP.Apply')}</span></Button></Tooltip></div>;
}
function PlanError(){
 const {translate}=useLocalization();
 return <div className={styles.panel}>{translate('AP.Error',en['AP.Error'])||en['AP.Error']}</div>;
}
class PlanBoundary extends React.Component<{}, {failed:boolean}>{state={failed:false};static getDerivedStateFromError(){return {failed:true}}componentDidCatch(error:Error,info:React.ErrorInfo){trace('render.failed',error.message+' '+info.componentStack)}render(){return this.state.failed?<PlanError/>:<><NameLabels/><Panel/><LandscapePanel/><Inspector/></>}}
const register:ModRegistrar=r=>{r.append('GameTopRight',MenuButton);r.append('Game',PlanBoundary);};
export const hasCSS=true;export default register;








function DetailGroup({s,id,extra,children}:{s:State;id:string;extra?:React.ReactNode;children:React.ReactNode}){
 const {translate}=useLocalization();
 const label=translate(id,(en as Record<string,string>)[id]||id)||id;
 const key=(s.planMode??0)+':'+id;
 const expanded=!s.collapsedDetails?.includes(key);
 return <>
  <div className={styles.detailTitle} role="heading" aria-level={3}>
   <Button className={styles.detailToggle} aria-label={label} aria-expanded={expanded}
    onSelect={()=>command('toggleDetail',key)}>
    <Glyph name={expanded?'down':'right'}/><span>{label}</span><i/>
   </Button>
   {extra}
  </div>
  {expanded&&children}
 </>;
}

function TowerControls({s,assets,parkingPicker,parkingOptions}:{s:State;assets:Asset[];parkingPicker:boolean;parkingOptions:React.ReactNode}){
 const {translate}=useLocalization();const t=(k:string)=>translate(k,(en as Record<string,string>)[k]||k)||k;
 const [q,setQ]=React.useState(t('AP.Tower.ParkingSearchDefault'));const [open,setOpen]=React.useState(parkingPicker?'towerParking':'');const v=s.tower;if(!v)return null;const locked=!!s.nativeActive||!!s.nativeCommitted;
 const parking=assets.filter(a=>assetMatches(a,q));const chosen=assets.find(a=>a.Id===v.parking);if(chosen&&!parking.some(a=>a.Id===chosen.Id))parking.unshift(chosen);
 const surfaces=v.surfaces||[];const surfaceName=(a:{Id:string;NameKey?:string})=>translate(a.NameKey||`Assets.NAME[${a.Id}]`,a.Id)||a.Id;
 // Gameface does not provide the native select.options contract used by React.
 const select=(label:string,value:string,cmd:string,items:{id:string;name:string}[],disabled=false)=><div className={styles.towerField}>
  <span className={label==='AP.Tower.Parking'?styles.hiddenLabel:undefined}>{t(label)}</span>
  <Button className={styles.towerChoice} disabled={locked||disabled} aria-expanded={open===cmd} onSelect={()=>setOpen(open===cmd?'':cmd)}>
   <span>{items.find(a=>a.id===value)?.name||value||t('AP.Tower.Choose')}</span><span className={open===cmd?styles.towerArrowOpen:styles.towerArrow}><Glyph name="down"/></span>
  </Button>
  {open===cmd&&<Scrollable className={styles.towerChoices} vertical horizontal={false} trackVisibility="always" smooth={false}>
   {items.map(a=><Button key={a.id} className={styles.towerOption+' '+(a.id===value?styles.selected:'')} disabled={locked||disabled} onSelect={()=>{command(cmd,a.id);setOpen('')}}>{a.name}</Button>)}
  </Scrollable>}
 </div>;
 const toggle=(label:string,on:boolean,cmd:string)=><Switch label={t(label)} on={on} run={()=>command(cmd)} disabled={locked}/>;
 const rules=(...ids:string[])=>ids.map(id=>{
  const r=v.rules?.find(rule=>rule.id===id);
  if(!r)return null;
  const label=t('AP.Tower.Rule.'+id);
  return r.max===1
   ?<Switch key={id} label={label} on={!!r.value} disabled={locked} run={()=>command('towerRule',id+'|'+(r.value?0:1))}/>
   :<TowerRule key={id} rule={r} locked={locked} label={label}/>;
 });
 return <div className={styles.towerControls}>
    <DetailGroup s={s} id="AP.Detail.Parking">
    {parkingOptions}
 <label className={styles.towerField}><span>{t('AP.Tower.ParkingSearch')}</span><input value={q} disabled={locked} onChange={e=>setQ(e.target.value)}/></label>
 {select('AP.Tower.Parking',v.parking,'towerParking',[{id:':none:',name:t('AP.Tower.NoParking')},...parking.map(a=>({id:a.Id,name:a.Name+' · '+a.Width+'×'+a.Depth+'m'}))])}
 {v.parking!==':none:'&&<small>{t('AP.Tower.AssetHint')}</small>}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Buildings">
 <div className={styles.switchRow}>{rules('BoundaryTurn','TwoFaces')}</div>
 {rules('MaxBuildings','GapTolerance','PackingStep')}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Facilities">
 {toggle('AP.Tower.Facility',v.facility,'towerFacility')}
 {rules('FacilityWidth','FacilityDepth')}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Roads">
 {toggle('AP.Tower.Paving',v.paving,'towerPaving')}
 {v.paving&&select('AP.Tower.EntranceSurface',v.entranceSurface,'towerEntranceSurface',surfaces.map(a=>({id:a.Id,name:surfaceName(a)})))}
 {rules('EntranceInset','RoadRadius','CurveGap','FrontCurveGap','ParallelGap')}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Turns">
 {rules('BranchGap','TurnaroundGap')}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Paths">
 <div className={styles.switchRow}>{rules('Walks','OutwardWalks')}</div>
 {rules('WalkRadius','WalkBoundary','BoundaryParallelRange','WalkParallelGap','RoadWalkGap')}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Junctions">
 {rules('WalkApproachAngle','ApproachExclusion','JunctionExclusion')}
    </DetailGroup>
    <DetailGroup s={s} id="AP.Detail.Links">
 {rules('LoopBridgeGap','CrossAreaPercent','CrossWalkGap','WalkCell')}
    </DetailGroup>
 </div>;
}

function TowerRule({rule:r,locked,label}:{rule:{id:string;value:number;defaultValue:number;min:number;max:number;step:number};locked:boolean;label:string}){
 const [value,setValue]=React.useState(String(r.value));React.useEffect(()=>setValue(String(r.value)),[r.value]);
 return <NumericControl diagram={r.id} baseline={r.defaultValue} unit={['Angle','WalkApproachAngle'].includes(r.id)?'°':r.id==='CrossAreaPercent'?'percent':r.id==='MaxBuildings'?'':'m'} disabled={locked} label={label} text={value} setText={setValue} min={r.min} max={r.max} step={r.step} commit={text=>{if(!locked&&Number.isFinite(Number(text)))command('towerRule',r.id+'|'+text)}}/>;
}




