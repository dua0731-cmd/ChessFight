# R1143: a quick look at the crests' shader without Unity: ModeCrest.cginc drawn by headless Chrome (WebGL 2) from the same
# pictures and numbers as the game (LobbyArt's Crest). Usage: python preview_crest.py <maps folder> <out.png> [pixels a page unit] [time] [pointer x,y]
import sys, os, base64, subprocess, tempfile, pathlib
here = pathlib.Path(__file__).resolve().parent
maps, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]).resolve()
dens = float(sys.argv[3]) if len(sys.argv) > 3 else 2
time = float(sys.argv[4]) if len(sys.argv) > 4 else 8.0
point = sys.argv[5] if len(sys.argv) > 5 else '0,0'
core = (here.parents[2] / 'Assets/Resources/Menu/ModeCrest.cginc').read_text(encoding='utf8')
url = lambda f: 'data:image/png;base64,' + base64.b64encode((maps / f).read_bytes()).decode()
pics = {n: [url('ModeCrest_' + n + t + '.png') for t in ('', '_N', '_M')] for n in ('PawnRush', 'SwordFight')}
page = r'''<!doctype html><meta charset=utf-8><style>body{margin:0;background:#2a1a10;font:900 27px "Malgun Gothic";color:#fbefd5}
.c{position:absolute;top:10px;width:309px;height:372px;background:rgb(44,25,14);border:1px solid rgb(112,95,82);border-radius:4px;overflow:hidden}
canvas{position:absolute;left:0;top:0;width:309px;height:340px}b{position:absolute;left:0;right:0;top:212px;text-align:center}</style>
<div class=c style="left:10px;border-color:#ffda8b"><canvas id=a></canvas><b>폰 러쉬</b></div><div class=c style="left:342px"><canvas id=b></canvas><b>소드 파이트</b></div>''' + ''.join('<img hidden id=%s%d src="%s">' % (n, i, u) for n in pics for i, u in enumerate(pics[n])) + r'''<script>
const CORE=''' + repr(core) + r''',D=''' + str(dens) + r''',T=''' + str(time) + r''',P=[''' + point + r'''];
const HEAD=`#version 300 es
precision highp float;precision highp int;
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define fmod mod
#define atan2 atan
#define saturate(x) clamp(x,0.0,1.0)
#define CREST_TEX(t,u) texture(t,u)
#define CREST_LOD(t,u,l) textureLod(t,u,l)
in vec2 uv;out vec4 o;uniform sampler2D _Colour,_Relief,_Stuff,_Main,_Spill;uniform vec4 _Size,_Place,_Light,_Mode,_Key,_Glow,_Sky,_Ground,_Step;
`+CORE;
const FR={crest:'void main(){o=Crest(uv);}',
down:'void main(){vec4 c=vec4(0);for(int y=0;y<4;y++)for(int x=0;x<4;x++){vec4 s=texture(_Main,uv+(vec2(x,y)-1.5)*_Step.xy);float m=max(s.x,max(s.y,s.z));c+=vec4(s.xyz*smoothstep(0.75,2.2,m),1.0);}o=vec4(c.xyz/16.0,1.0);}',
blur:'void main(){vec3 c=vec3(0);float w=0.0;for(int i=-9;i<=9;i++){float k=exp(-float(i*i)/28.0)+0.35*exp(-float(i*i)/4.0);c+=texture(_Main,uv+_Step.xy*float(i)).xyz*k;w+=k;}o=vec4(c/w,1.0);}',
end:'void main(){vec4 c=vec4(0);for(int y=0;y<2;y++)for(int x=0;x<2;x++)c+=texture(_Main,uv+(vec2(x,y)-0.5)*_Step.xy)*0.25;vec4 f=Finish(c,texture(_Spill,uv).xyz,gl_FragCoord.xy);f.xyz=mix(f.xyz*12.92,1.055*pow(f.xyz,vec3(1.0/2.4))-0.055,step(0.0031308,f.xyz));o=f;}'};
const LOG=t=>{document.title+=t+'\n'};const lin=h=>[1,3,5].map(i=>{let v=parseInt(h.slice(i,i+2),16)/255;return v<=.04045?v/12.92:((v+.055)/1.055)**2.4});
function draw(id,name,sword,on){
 const c=document.getElementById(id);c.width=309*D;c.height=340*D;const g=c.getContext('webgl2',{premultipliedAlpha:false,alpha:true,preserveDrawingBuffer:true});g.getExtension('EXT_color_buffer_float');g.getExtension('OES_texture_float_linear');
 const sh=(t,s)=>{const x=g.createShader(t);g.shaderSource(x,s);g.compileShader(x);if(!g.getShaderParameter(x,g.COMPILE_STATUS))throw g.getShaderInfoLog(x);return x};
 const pr={};for(const k in FR){const p=g.createProgram();g.attachShader(p,sh(g.VERTEX_SHADER,'#version 300 es\nout vec2 uv;void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);uv=p;gl_Position=vec4(p*2.0-1.0,0,1);}'));g.attachShader(p,sh(g.FRAGMENT_SHADER,HEAD+FR[k]));g.linkProgram(p);pr[k]=p}
 g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL,true);g.pixelStorei(g.UNPACK_COLORSPACE_CONVERSION_WEBGL,g.NONE);
 const tx=[];for(let i=0;i<3;i++){const im=document.getElementById(name+i);const t=g.createTexture();g.bindTexture(g.TEXTURE_2D,t);g.texImage2D(g.TEXTURE_2D,0,i?g.RGBA8:g.SRGB8_ALPHA8,g.RGBA,g.UNSIGNED_BYTE,im);g.generateMipmap(g.TEXTURE_2D);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_MIN_FILTER,g.LINEAR_MIPMAP_LINEAR);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_S,g.CLAMP_TO_EDGE);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_T,g.CLAMP_TO_EDGE);tx.push(t)}
 const rt=(w,h)=>{const t=g.createTexture();g.bindTexture(g.TEXTURE_2D,t);g.texImage2D(g.TEXTURE_2D,0,g.RGBA16F,w,h,0,g.RGBA,g.HALF_FLOAT,null);for(const k of[g.TEXTURE_MIN_FILTER,g.TEXTURE_MAG_FILTER])g.texParameteri(g.TEXTURE_2D,k,g.LINEAR);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_S,g.CLAMP_TO_EDGE);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_T,g.CLAMP_TO_EDGE);const f=g.createFramebuffer();g.bindFramebuffer(g.FRAMEBUFFER,f);g.framebufferTexture2D(g.FRAMEBUFFER,g.COLOR_ATTACHMENT0,g.TEXTURE_2D,t,0);return{t,f,w,h}};
 const W=c.width*2,H=c.height*2,big=rt(W,H),s1=rt(W>>3,H>>3),s2=rt(W>>3,H>>3);
 const LOOK=''' + (here / 'crest_look.json').read_text(encoding='utf8') + r''';const L=LOOK[name];
 const pass=(k,to,tex,u)=>{g.useProgram(pr[k]);g.bindFramebuffer(g.FRAMEBUFFER,to?to.f:null);g.viewport(0,0,to?to.w:c.width,to?to.h:c.height);let i=0;for(const n in tex){g.activeTexture(g.TEXTURE0+i);g.bindTexture(g.TEXTURE_2D,tex[n]);g.uniform1i(g.getUniformLocation(pr[k],n),i++)}for(const n in u)g.uniform4f(g.getUniformLocation(pr[k],n),...u[n]);g.drawArrays(g.TRIANGLES,0,3)};
 const col=(h,m,w)=>[...lin(h).map(v=>v*m),w];const k=D*2;
 pass('crest',big,{_Colour:tx[0],_Relief:tx[1],_Stuff:tx[2]},{_Size:[W,H,0,0],_Place:[W/2,H-131*k,204*k,0],_Light:[-.42+P[0]*.55,.60+P[1]*.45,P[0],P[1]],_Mode:[sword,on,0,T],_Key:col(L.key,L.keyPower,1),_Glow:col(L.glow,L.glowPower,1),_Sky:col(L.sky,L.skyPower,1),_Ground:col(L.ground,L.groundPower,1)});
 pass('down',s1,{_Main:big.t},{_Step:[2/W,2/H,0,0]});pass('blur',s2,{_Main:s1.t},{_Step:[8/W,0,0,0]});pass('blur',s1,{_Main:s2.t},{_Step:[0,8/H,0,0]});
 {const q=new Float32Array(4*9),v=[];for(const[t,x,y]of[[big,W>>1,H>>1],[big,9,9],[s1,20,20],[s1,s1.w>>1,s1.h>>1]]){g.bindFramebuffer(g.FRAMEBUFFER,t.f);g.readPixels(x,y,1,1,g.RGBA,g.FLOAT,q);v.push([...q.slice(0,4)])}LOG(name+JSON.stringify(v)+' gl '+g.getError()+' '+g.checkFramebufferStatus(g.FRAMEBUFFER))}
 pass('end',null,{_Main:big.t,_Spill:s1.t},{_Step:[1/W,1/H,0,0]});}
onload=()=>{try{draw('a','PawnRush',0,1);draw('b','SwordFight',1,0)}catch(e){document.body.innerHTML='<pre style="font:14px monospace;white-space:pre-wrap">'+e+'</pre>'}};
</script>'''
work = pathlib.Path(tempfile.mkdtemp(prefix='crest_'))
(work / 'p.html').write_text(page, encoding='utf8')
subprocess.run([r'C:/Program Files/Google/Chrome/Application/chrome.exe', '--headless=new', '--user-data-dir=' + str(work / 'u'), '--no-first-run', '--hide-scrollbars',
                '--force-device-scale-factor=' + str(dens), '--window-size=664,396', *(['--dump-dom'] if os.environ.get('CREST_LOG') else ['--screenshot=' + str(out)]), (work / 'p.html').as_uri()],
               stdout=None if os.environ.get('CREST_LOG') else subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=90)
print('drawn' if out.exists() else 'no picture', out)
