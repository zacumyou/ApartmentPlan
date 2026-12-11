// Check translated and computed text as it actually appears in the mod panel.
module.exports=function checkDisplayedUnits(root,{exclude=""}={}) {
    const walker=document.createTreeWalker(root,NodeFilter.SHOW_TEXT);
    const atom=/(?:^|[^\p{L}\d])[-+]?\d+(?:[.,]\d+)?\s*(?:km\/h|m\/s|km|cm|mm|m²|m³|m|kg|ms|s|°|%)(?![\p{L}\d])/u;
    let prior=null,node;
    while ((node=walker.nextNode())) {
        const el=node.parentElement,text=node.textContent.trim();
        if (!text || !el.getClientRects().length) continue;
        if (el.closest("[data-ui-unit-controls] button[aria-pressed]") ||
            el.closest("[data-ui-quantity]") || (exclude && el.closest(exclude))) {prior=null;continue;}
        if (atom.test(text) || (/^(?:km\/h|m\/s|km|cm|mm|m²|m³|m|kg|ms|s|°|%)$/.test(text) &&
            prior && /\d$/.test(prior.textContent.trim()) && prior.parentElement.parentElement.contains(el)))
            throw Error("Unprotected value and unit: "+el.outerHTML.slice(0,240));
        prior=node;
    }
};
