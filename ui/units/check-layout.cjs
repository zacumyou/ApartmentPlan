// Pass to Playwright locator.evaluateAll() for visible quantities in one UI state.
module.exports = function checkQuantities(elements) {
    if (!elements.length) throw Error("Expected a visible quantity");
    for (const element of elements) {
        const range = document.createRange();
        range.selectNodeContents(element);
        const rects = range.getClientRects();
        const box = element.getBoundingClientRect();
        const fail = reason => {throw Error(reason+" ["+element.textContent+"]");};
        if (element.childNodes.length!==1 || element.firstChild.nodeType!==Node.TEXT_NODE ||
            rects.length!==1 || !box.width) fail("Quantity must occupy one text node and one line");
        if (rects[0].width>box.width+1 || getComputedStyle(element).whiteSpace!=="nowrap" ||
            getComputedStyle(element).flexShrink!=="0") fail("Quantity can wrap, shrink or overflow");
        for (let parent=element.parentElement; parent; parent=parent.parentElement) {
            if (parent.clientWidth && getComputedStyle(parent).display!=="inline") {
                const bounds=parent.getBoundingClientRect();
                if (rects[0].left<bounds.left-1 || rects[0].right>bounds.right+1)
                    fail("Quantity extends beyond "+parent.tagName+"."+parent.className);
            }
        }
    }
};
