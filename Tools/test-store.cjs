// Desde la raíz, con Playwright y Chromium instalados: node Tools/test-store.cjs
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const src = require('node:fs').readFileSync('Web/host.js', 'utf8');
(async () => {
  const browser = await chromium.launch(process.env.CHROMIUM ? {executablePath: process.env.CHROMIUM} : {});
  try {
    const page = await browser.newPage();
    await page.route('http://localhost/**', r => r.fulfill({body:'<html></html>', contentType:'text/html'}));
    await page.goto('http://localhost/');
    await page.addScriptTag({content: `
      const STAMPS='~fechas', spanish=true, pushed=[], cloud={push:n=>pushed.push(n), keeps:()=>true};
      let warnings=0; window.alert=()=>warnings++;
      ${src.slice(src.indexOf('const store ='),src.indexOf('const cloud ='))}
    `});
    const result = await page.evaluate(async () => {
      await store.open();
      store.put('a','old',10);
      await store.get('a');
      const original = IDBObjectStore.prototype.put;
      IDBObjectStore.prototype.put = function(v,k) {
        if (k==='~fechas' && JSON.parse(v).a!==10) throw Error('sin espacio');
        return original.call(this,v,k);
      };
      store.put('a','bad');
      store.put('b','new',30);
      const data = [await store.get('a'),await store.get('b'),JSON.parse(await store.get(STAMPS))];
      IDBObjectStore.prototype.put = original;
      store.remove('a',40);
      data.push(await store.get('a'), JSON.parse(await store.get(STAMPS)));
      store.db.close(); store.db=null; store.local=true;
      store.put('c','before',50);
      const set = Storage.prototype.setItem;
      Storage.prototype.setItem = function(k,v) {
        if(k==='potrero/~fechas') throw Error('sin espacio');
        set.call(this,k,v);
      };
      store.put('c','after');
      data.push(await store.get('c'),store.when.c,pushed,warnings);
      return data;
    });
    assert.deepEqual(result,['old','new',{a:10,b:30},undefined,{a:40,b:30},'before',50,[],1]);
    console.log('OK IndexedDB + localStorage');
  } finally { await browser.close(); }
})();
