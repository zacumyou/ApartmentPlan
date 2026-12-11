const fs=require('fs'),path=require('path');
const root=path.resolve(__dirname,'..'),read=p=>fs.readFileSync(path.join(root,p),'utf8');
const script=code=>'<script>'+code.replace(/<\/script/gi,'<\\/script')+'</script>';
const mod=read('package/ApartmentPlan.mjs');
const contents=[read('tools/interactive-shell.html').replace('<style>',require('./installed-ui.cjs')()+'<style>'),'<style>'+read('package/ApartmentPlan.css')+'</style>',
 '<iframe id="game-library" hidden></iframe>',
 script("const host=document.getElementById('game-library').contentWindow;host.document.open();host.document.write("+JSON.stringify('<!doctype html><body><script src="'+require('url').pathToFileURL(path.join(process.env.CSII_INSTALLATIONPATH,'Cities2_Data/Content/Game/UI/index.js')).href+'"></script>')+");host.document.close();"),
 script('window.addEventListener("load",()=>{const React=window.React=host.React, ReactDOM=window.ReactDOM=host.ReactDOM;const translations='+read('lang/'+(process.env.AP_PREVIEW_LANG||'ko-KR')+'.json')+';\n'+read('tools/interactive-dummy.js')+(process.env.AP_UNIT_PREVIEW?'\nscene("preview");Object.assign(state,{planMode:1,villaGap:-2.5,villaRoadOverlap:0.8,villaMainSpacing:120,villaBoundary:2});publish();\n':'')+
 'const moduleURL=URL.createObjectURL(new Blob(['+JSON.stringify(mod)+'],{type:"text/javascript"}));import(moduleURL).then(m=>{const panels=[];m.default({append:(slot,component)=>panels.push(h(component,{key:slot}))});host.ReactDOMClient.createRoot(document.getElementById("app")).render(h(React.Fragment,null,...panels));URL.revokeObjectURL(moduleURL)}).catch(e=>document.getElementById("feedback").textContent=e.message)});')];
fs.writeFileSync(process.env.AP_UNIT_PREVIEW||path.join(root,'docs/interactive-preview/index.html'),contents.join('\n'));

