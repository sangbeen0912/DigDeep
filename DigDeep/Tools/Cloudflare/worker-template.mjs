// These public build constants are substituted by Deploy-Cloudflare.py.
const INDEX_HTML = __DIGDEEP_HTML__;
const RELEASE = __DIGDEEP_RELEASE__;
export default {
  async fetch(request, env) {
    const path = new URL(request.url).pathname;
    const headers = {'Cache-Control':'no-store','Cloudflare-CDN-Cache-Control':'no-store','X-DigDeep-Release':RELEASE.built_at};
    if(path==='/' || path==='/index.html') {
      return new Response(request.method==='HEAD'?null:INDEX_HTML,{headers:{...headers,'Content-Type':'text/html; charset=utf-8'}});
    }
    if(path==='/release.json') {
      return new Response(request.method==='HEAD'?null:JSON.stringify(RELEASE),{headers:{...headers,'Content-Type':'application/json; charset=utf-8'}});
    }
    const asset=await env.ASSETS.fetch(request);
    const responseHeaders=new Headers(asset.headers);
    responseHeaders.set('X-DigDeep-Release',RELEASE.built_at);
    if(path.startsWith('/Build/')) {
      responseHeaders.set('Cache-Control','no-cache');
      if((asset.ok||asset.status===304)&&path.endsWith('.unityweb')) {
        responseHeaders.set('Content-Encoding','gzip');
        responseHeaders.set('Content-Type',path.endsWith('.wasm.unityweb')?'application/wasm':path.endsWith('.js.unityweb')?'application/javascript':'application/octet-stream');
        responseHeaders.delete('Content-Length');
      }
    }
    if(asset.status>=400)responseHeaders.set('Cache-Control','no-store');
    return new Response(asset.body,{status:asset.status,statusText:asset.statusText,headers:responseHeaders,encodeBody:"manual"});
  }
};
