/* Run from the UI package. TypeScript is a development dependency of the caller. */
const fs = require("node:fs");
const path = require("node:path");
const {createRequire} = require("node:module");
const ts = createRequire(path.join(process.cwd(),"package.json"))("typescript");
const root = path.resolve(process.argv[2] || ".");
const units = "(?:km/h|m/s|km|cm|mm|m²|m³|m|kg|ms|s|°|%)";
const unitStart = new RegExp("^\\s*"+units+"(?:$|[\\s)])","u");
const literalQuantity = new RegExp("\\d\\s*"+units+"(?:$|[\\s)])","u");
const errors = [];

function inspect(file) {
    const source = ts.createSourceFile(file,fs.readFileSync(file,"utf8"),ts.ScriptTarget.Latest,true,
        file.endsWith(".ts") ? ts.ScriptKind.TS : ts.ScriptKind.TSX);
    const locals = new Map();
    function index(n) {
        if (ts.isVariableDeclaration(n) && ts.isIdentifier(n.name) && n.initializer) locals.set(n.name.text,n.initializer);
        ts.forEachChild(n,index);
    }
    index(source);
    function textHasUnit(s) {return unitStart.test(s) || literalQuantity.test(s) || /^\s*\((?:%|°|m|cm|km)\)\s*$/.test(s);}
    function unsafe(n,seen=new Set()) {
        if (!n || seen.has(n)) return false;
        seen.add(n);
        if (ts.isStringLiteralLike(n)) return textHasUnit(n.text);
        if (ts.isTemplateExpression(n)) return textHasUnit(n.head.text) || n.templateSpans.some(s=>textHasUnit(s.literal.text));
        if (ts.isIdentifier(n)) return unsafe(locals.get(n.text),seen);
        if (ts.isConditionalExpression(n)) return unsafe(n.whenTrue,seen) || unsafe(n.whenFalse,seen);
        if (ts.isParenthesizedExpression(n)) return unsafe(n.expression,seen);
        if (ts.isBinaryExpression(n) && n.operatorToken.kind===ts.SyntaxKind.PlusToken)
            return unsafe(n.left,seen) || unsafe(n.right,seen) || (ts.isIdentifier(n.right) && /^(?:unit|unitName|unitSymbol)$/i.test(n.right.text));
        return false;
    }
    function visit(n) {
        const raw = ts.isJsxText(n) ? textHasUnit(n.text) : ts.isJsxExpression(n) && !ts.isJsxAttribute(n.parent)
            && (unsafe(n.expression) || (n.expression && ts.isIdentifier(n.expression) && /^(?:unit|unitName|unitSymbol)$/i.test(n.expression.text)));
        if (raw) {
            const {line,character}=source.getLineAndCharacterOfPosition(n.getStart(source));
            errors.push(path.relative(process.cwd(),file)+":"+(line+1)+":"+(character+1)+" Use ValueUnit, UnitCaption or UnitControls");
        }
        ts.forEachChild(n,visit);
    }
    visit(source);
}

function scan(dir) {
    for (const item of fs.readdirSync(dir,{withFileTypes:true})) {
        const file=path.join(dir,item.name);
        if (item.isDirectory() && !["node_modules","dist","build","coverage",".git"].includes(item.name)) scan(file);
        if (item.isFile() && /\.(?:[cm]?[jt]s|[jt]sx)$/.test(file) && !file.endsWith(".d.ts")) inspect(file);
    }
}
if (fs.statSync(root).isDirectory()) scan(root); else inspect(root);
if (errors.length) {console.error(errors.join("\n"));process.exitCode=1;}
