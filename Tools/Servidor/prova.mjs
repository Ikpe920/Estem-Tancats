// Prova del servidor de sales: node prova.mjs ws://localhost:8787
import assert from "node:assert";
const base = process.argv[2];
const obre = (cami) => new Promise((si, no) => {
  const ws = new WebSocket(base + cami), cua = [], esperen = [];
  ws.binaryType = "arraybuffer";
  ws.onmessage = (e) => { const b = [...new Uint8Array(e.data)]; esperen.length ? esperen.shift()(b) : cua.push(b); };
  const tancat = new Promise((r) => (ws.onclose = r));
  ws.onerror = no;
  ws.onopen = () => si({ ws, tancat, envia: (b) => ws.send(new Uint8Array(b)),
    rep: () => cua.length ? Promise.resolve(cua.shift()) : new Promise((r, x) => { esperen.push(r); setTimeout(() => x(new Error("no arriba res")), 4000).unref(); }) });
});
const C = "/sala/" + Array.from({ length: 5 }, () => "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"[Math.random() * 32 | 0]).join("");
let x = await obre(C); assert.deepEqual(await x.rep(), [1, 1]); await x.tancat;                 // encara no hi ha cap sala
let a = await obre(C + "?rol=amfitrio&clau=k1"); assert.deepEqual(await a.rep(), [0]);
x = await obre(C + "?rol=amfitrio&clau=altra"); assert.deepEqual(await x.rep(), [1, 3]);        // codi ocupat
const c1 = await obre(C); assert.deepEqual(await c1.rep(), [0]); assert.deepEqual(await a.rep(), [3, 1]);
const c2 = await obre(C); assert.deepEqual(await c2.rep(), [0]); assert.deepEqual(await a.rep(), [3, 2]);
c1.envia([2, 7, 8]); assert.deepEqual(await a.rep(), [2, 1, 7, 8]);
a.envia([9]); assert.deepEqual(await a.rep(), [9]); a.envia([2, 1, 2, 0, 0, 0, 5, 6, 2, 1, 0, 0, 0, 9]);                              // un missatge amb dos destins
assert.deepEqual(await c1.rep(), [2, 5, 6]); assert.deepEqual(await c2.rep(), [2, 9]);
a.envia([2, 1, 255, 0, 0, 0, 1]);                                                               // mida falsa: no passa res
const gros = new Array(300000).fill(3); c2.envia([2, ...gros]); assert.equal((await a.rep()).length, 300002);
a.envia([4, 1]); await c1.tancat;                                                               // fora
c2.ws.close(); let r = await a.rep(); if (r[1] === 1) r = await a.rep(); assert.deepEqual(r, [4, 2]);
const c3 = await obre(C); await c3.rep(); assert.deepEqual(await a.rep(), [3, 3]);              // no es repeteix el número
const a2 = await obre(C + "?rol=amfitrio&clau=k1"); assert.deepEqual(await a2.rep(), [0]);      // l'amfitrió torna
await c3.tancat; await a.tancat;
const c4 = await obre(C); await c4.rep(); assert.deepEqual(await a2.rep(), [3, 4]);
a2.ws.close(); await c4.tancat;                                                                 // sense amfitrió, tothom fora
x = await obre(C); assert.deepEqual(await x.rep(), [1, 1]);
console.log("Tot bé");
process.exit(0);
