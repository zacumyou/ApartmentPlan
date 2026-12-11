const fs = require('fs');
const path = require('path');
const {pathToFileURL} = require('url');

// These file URLs keep the installed game resources local to the tester's PC.
module.exports = function installedUiProfile(installation = process.env.CSII_INSTALLATIONPATH) {
  if (!installation) throw Error('Set CSII_INSTALLATIONPATH to the installed game directory.');
  const ui = path.join(installation, 'Cities2_Data/Content/Game/UI');
  function resource(name) {
    const file = path.join(ui, name);
    fs.accessSync(file, fs.constants.R_OK);
    return pathToFileURL(file).href;
  }
  const faces = ['Overpass','NotoSans','NotoSansKR'].flatMap((file, index) =>
    ['Regular','Bold'].map((weight, bold) =>
      '@font-face{font-family:"'+['Overpass','Noto Sans','Noto Sans KR'][index]+'";font-weight:'+
      (bold ? 700 : 400)+';src:url("'+resource('Fonts/'+file+'-'+weight+'.ttf')+'") format("truetype")}'));
  return '<link rel="stylesheet" href="'+resource('index.css')+'"><style>'+faces.join('\n')+'</style>';
};
