const path=require('node:path'), {execFileSync}=require('node:child_process');
const verify=require('./units/verify-build.cjs');
const deps=path.resolve(__dirname,'node_modules');
process.env.NODE_PATH=[deps,process.env.NODE_PATH].filter(Boolean).join(path.delimiter);
const cwd=path.resolve(__dirname,'..');
verify({
  uiDir:__dirname,sourceDir:path.join(__dirname,'src'),
  compile(){
    execFileSync(process.execPath,[path.join(deps,'webpack/bin/webpack.js'),'--config','ui/webpack.config.js'],{cwd,stdio:'inherit'});
    return path.join(cwd,'package');
  },
  verifyLayout(){execFileSync('python',['-X','utf8','tools/check-villa-units.py'],{cwd,stdio:'inherit'});}
}).catch(e=>{console.error(e);process.exitCode=1;});
