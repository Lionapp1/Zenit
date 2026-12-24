namespace Zenit;

internal static class ReaderMode
{
    public const string Script = @"
(function(){
  try {
    var old = document.getElementById('zenit-reader-root');
    if (old) { old.remove(); return 'off'; }
    function textLen(el){ return (el && (el.innerText||'').trim().length) || 0; }
    function pick(){
      var sels = ['article','main','[role=main]','.article','.post-content','.entry-content','.article-content','.content','.story-body','#content'];
      for (var i=0;i<sels.length;i++){ var el=document.querySelector(sels[i]); if (el && textLen(el)>350) return el; }
      var best=null, bestLen=0;
      var nodes=document.querySelectorAll('article,main,section,div');
      for (var j=0;j<nodes.length;j++){
        var n=nodes[j]; if (!n||!n.querySelectorAll) continue;
        var p=n.querySelectorAll('p'); if (p.length<3) continue;
        var len=0; for (var k=0;k<p.length;k++){ len+=(p[k].innerText||'').trim().length; }
        var linkLen=0; var links=n.querySelectorAll('a'); for (var m=0;m<links.length;m++){ linkLen+=(links[m].innerText||'').trim().length; }
        if (linkLen>len*0.55) continue;
        if (len>bestLen){ bestLen=len; best=n; }
      }
      return best || document.body;
    }
    var src = pick();
    var title = (document.querySelector('h1') && document.querySelector('h1').innerText) || document.title || 'Okuma Modu';
    var clone = src.cloneNode(true);
    var removeSel = 'script,style,noscript,iframe,nav,aside,footer,form,button,input,select,textarea,[role=navigation],[role=banner],.ad,.ads,.advert,.share,.social,.newsletter,.subscribe,.related,.comments,.comment';
    try { clone.querySelectorAll(removeSel).forEach(function(n){ n.remove(); }); } catch(e){}
    var blocks=[]; var seen=new Set();
    clone.querySelectorAll('h1,h2,h3,h4,h5,h6,p,blockquote,pre,img').forEach(function(n){
      if (seen.has(n)) return;
      if (n.tagName==='IMG'){
        var srcUrl=n.currentSrc||n.src||'';
        if (srcUrl && srcUrl.indexOf('data:')!==0 && (n.naturalWidth||2)>1) blocks.push({t:'img', src:srcUrl, alt:n.alt||''});
        return;
      }
      var txt=(n.innerText||'').replace(/\s+/g,' ').trim();
      if (!txt || txt.length<2) return;
      var tag=n.tagName.toLowerCase();
      if (tag==='p' && txt.length<25) return;
      blocks.push({t:tag, text:txt}); seen.add(n);
    });
    if (blocks.length===0) blocks.push({t:'p', text:(src.innerText||'').trim().slice(0,12000) || 'Icerik bulunamadi.'});
    var root=document.createElement('div'); root.id='zenit-reader-root';
    root.style.cssText='position:fixed;inset:0;z-index:2147483647;background:#F6F7F9;color:#1F2430;overflow:auto;';
    root.innerHTML='<div id=zenit-reader-bar style=\'position:sticky;top:0;z-index:2;display:flex;gap:8px;align-items:center;justify-content:space-between;padding:10px 16px;background:rgba(246,247,249,.94);backdrop-filter:blur(10px);border-bottom:1px solid #E5E7EB;font-family:-apple-system,BlinkMacSystemFont,Segoe UI,Roboto,Arial,sans-serif;\'>'
      +'<div style=\'font-weight:700;font-size:14px;color:#2B7FFF;\'>Zenit Okuma Modu</div>'
      +'<div style=\'display:flex;gap:8px;align-items:center;\'>'
      +'<button id=zenit-r-dec style=\'border:1px solid #D1D5DB;background:#fff;border-radius:8px;padding:6px 10px;cursor:pointer;\'>A-</button>'
      +'<button id=zenit-r-inc style=\'border:1px solid #D1D5DB;background:#fff;border-radius:8px;padding:6px 10px;cursor:pointer;\'>A+</button>'
      +'<button id=zenit-r-theme style=\'border:1px solid #D1D5DB;background:#fff;border-radius:8px;padding:6px 10px;cursor:pointer;\'>Gece</button>'
      +'<button id=zenit-r-close style=\'border:1px solid #D1D5DB;background:#2B7FFF;color:#fff;border-radius:8px;padding:6px 12px;cursor:pointer;\'>Kapat</button>'
      +'</div></div><div id=zenit-reader-body style=\'max-width:760px;margin:28px auto;padding:0 20px 60px;font-size:20px;line-height:1.75;font-family:Georgia,Times New Roman,serif;\'></div>';
    var body=root.querySelector('#zenit-reader-body');
    var h=document.createElement('h1'); h.textContent=title; h.style.cssText='font-size:34px;line-height:1.25;margin:0 0 10px;font-weight:700;'; body.appendChild(h);
    var meta=document.createElement('div'); meta.textContent=location.hostname; meta.style.cssText='font-family:-apple-system,BlinkMacSystemFont,Segoe UI,Roboto,Arial,sans-serif;font-size:13px;color:#6B7280;margin-bottom:24px;'; body.appendChild(meta);
    blocks.forEach(function(b){
      if (b.t==='img'){ var img=document.createElement('img'); img.src=b.src; img.alt=b.alt||''; img.loading='lazy'; img.style.cssText='max-width:100%;height:auto;border-radius:10px;margin:16px 0;display:block;'; body.appendChild(img); return; }
      var tag=b.t==='h1'?'h2':b.t; if(!/^(h2|h3|h4|h5|h6|p|blockquote|pre)$/.test(tag)) tag='p';
      var el=document.createElement(tag); el.textContent=b.text;
      if(tag==='p') el.style.margin='0 0 16px';
      if(tag==='h2') el.style.cssText='font-size:30px;line-height:1.3;margin:28px 0 12px;font-weight:700;';
      if(tag==='h3'||tag==='h4'||tag==='h5'||tag==='h6') el.style.cssText='font-size:24px;line-height:1.35;margin:24px 0 10px;font-weight:700;';
      if(tag==='blockquote') el.style.cssText='margin:18px 0;padding:8px 16px;border-left:4px solid #2B7FFF;color:#4B5563;';
      if(tag==='pre') el.style.cssText='white-space:pre-wrap;background:#F1F3F5;padding:12px;border-radius:8px;overflow:auto;';
      body.appendChild(el);
    });
    document.documentElement.appendChild(root);
    var size=20,dark=false;
    function apply(){ body.style.fontSize=size+'px'; root.style.background=dark?'#16181D':'#F6F7F9'; root.style.color=dark?'#E8EAED':'#1F2430'; var bar=root.querySelector('#zenit-reader-bar'); bar.style.background=dark?'rgba(22,24,29,.94)':'rgba(246,247,249,.94)'; bar.style.borderBottomColor=dark?'#2F333A':'#E5E7EB'; meta.style.color=dark?'#A0A7B4':'#6B7280'; root.querySelectorAll('blockquote').forEach(function(q){ q.style.color=dark?'#C8CDD5':'#4B5563'; }); root.querySelector('#zenit-r-theme').textContent=dark?'Gunduz':'Gece'; }
    root.querySelector('#zenit-r-inc').onclick=function(){ size=Math.min(34,size+2); apply(); };
    root.querySelector('#zenit-r-dec').onclick=function(){ size=Math.max(14,size-2); apply(); };
    root.querySelector('#zenit-r-theme').onclick=function(){ dark=!dark; apply(); };
    root.querySelector('#zenit-r-close').onclick=function(){ root.remove(); };
    document.addEventListener('keydown', function escClose(ev){ if(!document.getElementById('zenit-reader-root')){ document.removeEventListener('keydown', escClose); return; } if(ev.key==='Escape'){ root.remove(); document.removeEventListener('keydown', escClose);} }, true);
    return 'on';
  } catch(e) { return 'err'; }
})();
";
}
