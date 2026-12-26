// El servidor de sales: uneix els jugadors d'una partida en línia amb un codi curt.
// No sap res del joc: només passa els missatges entre l'amfitrió i els altres. Cada sala és un objecte (Durable Object).
// L'altra banda és Assets/Scripts/NetRelay.cs: si canvia el format, s'han de canviar tots dos.
//
//   wss://.../sala/CODI?rol=amfitrio&clau=...   crea la sala
//   wss://.../sala/CODI                         hi entra
//
// Tots els missatges són binaris i comencen amb un byte:
//   0 fet, ja hi ets · 1 no [motiu] · 2 dades · 3 ha entrat [id] · 4 ha sortit / fora [id] · 9 segueixo aquí (es torna igual)
//   dades de l'amfitrió: 2 i, per a cada destí, [id][mida, 4 bytes][dades]; a l'amfitrió li arriben com 2 [id][dades]
import { DurableObject } from "cloudflare:workers";

const FET = 0, NO = 1, DADES = 2, ENTRA = 3, SURT = 4, VIU = 9;
const NO_HI_ES = 1, PLENA = 2, CODI_OCUPAT = 3;
const MAX_CONVIDATS = 6;          // el joc en deixa entrar 3: la resta els avisa ell que és plena
const MAX_MISSATGE = 1000 * 1000;
const CODI = /^\/sala\/([A-HJ-NP-Z2-9]{5})$/;

export default {
  async fetch(request, env) {
    const m = CODI.exec(new URL(request.url).pathname);
    if (!m) return new Response("Servidor de sales d'Estem Tancats", { status: 200 });
    if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") return new Response("Cal un WebSocket", { status: 426 });
    return env.SALES.get(env.SALES.idFromName(m[1])).fetch(request);
  },
};

export class Sala extends DurableObject {
  async fetch(request) {
    const url = new URL(request.url);
    const [client, ws] = Object.values(new WebSocketPair());
    const vell = this.amfitrio();

    if (url.searchParams.get("rol") === "amfitrio") {
      const clau = (url.searchParams.get("clau") || "").slice(0, 64);
      if (vell && vell.deserializeAttachment().clau !== clau) return this.rebutja(client, ws, CODI_OCUPAT);
      // el mateix amfitrió, que torna després d'un tall: comença de nou
      for (const s of this.ctx.getWebSockets()) this.tanca(s);
      this.ctx.acceptWebSocket(ws);
      ws.serializeAttachment({ amfitrio: true, clau });
    } else {
      if (!vell) return this.rebutja(client, ws, NO_HI_ES);
      const ids = new Set(this.convidats().map((s) => s.deserializeAttachment().id));
      if (ids.size >= MAX_CONVIDATS) return this.rebutja(client, ws, PLENA);
      // un número que no s'hagi fet servir fa poc: els missatges endarrerits d'un que ha marxat no han d'arribar a un altre
      let id = ((await this.ctx.storage.get("ultim")) || 0) + 1;
      while (id > 250 || ids.has(id)) id = id > 250 ? 1 : id + 1;
      await this.ctx.storage.put("ultim", id);
      const ara = this.amfitrio(); // potser ha marxat mentre es desava
      if (!ara) return this.rebutja(client, ws, NO_HI_ES);
      this.ctx.acceptWebSocket(ws);
      ws.serializeAttachment({ id });
      this.envia(ara, [ENTRA, id]);
    }
    this.envia(ws, [FET]);
    return new Response(null, { status: 101, webSocket: client });
  }

  webSocketMessage(ws, missatge) {
    if (typeof missatge === "string") return;
    if (missatge.byteLength > MAX_MISSATGE) return this.marxa(ws);
    const b = new Uint8Array(missatge);
    const qui = ws.deserializeAttachment();
    if (!qui || b.length === 0) return;
    if (b[0] === VIU) return this.envia(ws, [VIU]);

    if (!qui.amfitrio) {
      const a = b[0] === DADES && this.amfitrio();
      if (!a) return;
      const cap = new Uint8Array(b.length + 1);
      cap[0] = DADES;
      cap[1] = qui.id;
      cap.set(b.subarray(1), 2);
      this.envia(a, cap);
      return;
    }
    if (b[0] === SURT) {
      const s = this.convidat(b[1]);
      if (s) this.tanca(s);
    } else if (b[0] === DADES) {
      const v = new DataView(missatge);
      for (let i = 1; i + 5 <= b.length; ) {
        const id = b[i], n = v.getUint32(i + 1, true);
        i += 5;
        if (i + n > b.length) return;
        const s = this.convidat(id);
        if (s) {
          const d = new Uint8Array(n + 1);
          d[0] = DADES;
          d.set(b.subarray(i, i + n), 1);
          this.envia(s, d);
        }
        i += n;
      }
    }
  }

  webSocketClose(ws) { this.marxa(ws); }
  webSocketError(ws) { this.marxa(ws); }

  // algú se n'ha anat (o l'hem de treure)
  marxa(ws) {
    const qui = ws.deserializeAttachment();
    this.tanca(ws);
    if (!qui || qui.fora) return;
    if (qui.amfitrio) for (const s of this.convidats()) this.tanca(s);
    else {
      const a = this.amfitrio();
      if (a) this.envia(a, [SURT, qui.id]);
    }
  }

  // un que ja hem tancat encara pot sortir a la llista una estona: la marca "fora" el descarta
  vius() { return this.ctx.getWebSockets().filter((s) => { const q = s.deserializeAttachment(); return q && !q.fora; }); }
  amfitrio() { return this.vius().find((s) => s.deserializeAttachment().amfitrio); }
  convidats() { return this.vius().filter((s) => !s.deserializeAttachment().amfitrio); }
  convidat(id) { return this.convidats().find((s) => s.deserializeAttachment().id === id); }

  tanca(ws) {
    ws.serializeAttachment({ ...ws.deserializeAttachment(), fora: true });
    try { ws.close(1000); } catch {}
  }

  envia(ws, bytes) { try { ws.send(bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes)); } catch {} }

  rebutja(client, ws, motiu) {
    ws.accept();
    ws.send(new Uint8Array([NO, motiu]));
    ws.close(1000);
    return new Response(null, { status: 101, webSocket: client });
  }
}
