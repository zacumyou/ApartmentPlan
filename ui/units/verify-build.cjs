// The bundler returns an in-memory bundle or staging path. Publish it only after this resolves.
const path=require("node:path");
const {execFileSync}=require("node:child_process");

module.exports=async function verifyUiBuild({uiDir,sourceDir=uiDir,compile,verifyLayout}) {
    execFileSync(process.execPath,[path.join(__dirname,"check-source.cjs"),sourceDir],{cwd:uiDir,stdio:"inherit"});
    const output=await compile();
    await verifyLayout(output);
    return output;
};
