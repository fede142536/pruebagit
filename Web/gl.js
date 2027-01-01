// Lo que el juego le pide al navegador: dibujo (WebGL2), letras, sonido, guardado y teclado. Lo llama Web/Js.cs.
'use strict';
const Gfx = (() => {
  let gl, heap = null, W = 1, H = 1, aniso = null, anisoLimit = 1, dirty = true, scale = 1, samples = 1, frameClear = false;
  const meshes = new Map(), textures = new Map(), targets = new Map();
  let screenTarget = null, white, atlas, ui, trail, quad;
  const P = {};

  // ---------------------------------------------------------------- Programas
  const LIGHT = `uniform mediump vec3 uL;uniform mediump float uAmt;`;
  const CROWD = `uniform vec4 uCrowd,uCheer;uniform vec3 uPitch;uniform float uTime;
vec3 cheer(vec3 p,float a){vec2 d=max(abs(p.xz)-uPitch.xy-uPitch.z,0.),t=-sign(p.xz)*d/(d.x+d.y+.001);float h=(1.-a)/.1*.8;
float g=2.9*uCheer.w*(1.-.35*(.5+.5*sin(uTime*9.+1.3*p.x+1.1*p.z)));p.y+=h*(1.-cos(g));p.xz+=t*h*sin(g);
float s=.3*(d.x*(p.x<0.?uCheer.x:uCheer.y)+d.y*uCheer.z)/(d.x+d.y+.001);p.xz-=sign(p.xz)*d*s;p.y-=.5*s*(d.x+d.y);return p;}
vec3 bounce(vec3 p){bool e=abs(p.x)>uPitch.x+1.&&abs(p.z)<uPitch.y+8.;float a=e?(p.x<0.?uCrowd.x:uCrowd.y):uCrowd.z,s=mix(2.6,6.2,a);
float w=sin(uTime*s+1.9*p.x+2.7*p.z),v=sin(uTime*s*1.37+3.1*p.x-2.3*p.z);
p.y+=(.5+.25*w+.25*v)*mix(.02,.14,a)+abs(sin(uTime*9.+.6*p.x+.9*p.z))*.3*uCrowd.w;return p;}`;
  const QUAD = `out vec2 vU;void main(){vec2 p=vec2(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.);vU=p*.5+.5;gl_Position=vec4(p,0.,1.);}`;
  const SOURCES = {
    unlit: [`layout(location=0)in vec3 aP;layout(location=3)in vec2 aU;uniform mat4 uVP;uniform mat4x3 uW;uniform vec4 uST;out vec2 vU;
void main(){gl_Position=uVP*vec4(uW*vec4(aP,1.),1.);vU=aU*uST.xy+uST.zw;}`,
    `uniform vec4 uC;uniform sampler2D uT;in vec2 vU;out vec4 o;void main(){o=vec4(uC.rgb*texture(uT,vU).rgb,1.);}`],
    sprite: [`layout(location=0)in vec3 aP;layout(location=2)in vec4 aC;layout(location=3)in vec2 aU;uniform mat4 uVP;uniform mat4x3 uW;out vec2 vU;out vec4 vC;
void main(){gl_Position=uVP*vec4(uW*vec4(aP,1.),1.);vU=aU;vC=aC;}`,
    `uniform vec4 uC;uniform sampler2D uT;in vec2 vU;in vec4 vC;out vec4 o;void main(){vec4 c=uC*vC*texture(uT,vU);o=vec4(c.rgb*c.a,c.a);}`],
    // Público y otras figuras sin huesos: la luz se calcula por vértice (son muchas y se ven de lejos).
    lit: [`layout(location=0)in vec3 aP;layout(location=1)in vec3 aN;layout(location=2)in vec4 aC;uniform mat4 uVP;uniform mat4x3 uW;uniform vec4 uC;uniform vec2 uGain;uniform float uBounce;${LIGHT}${CROWD}out mediump vec3 vC;
void main(){vec3 p=uW*vec4(aP,1.);if(uBounce>.5){p=bounce(p);if(dot(uCheer,uCheer)>0.)p=cheer(p,aC.a);}gl_Position=uVP*vec4(p,1.);float d=dot(normalize(mat3(uW)*aN+1e-6),uL);
vC=aC.rgb*uC.rgb*mix(1.,clamp((d+.5)/1.5,0.,1.)*uGain.x+uGain.y,uAmt);}`,
    `in vec3 vC;out vec4 o;void main(){o=vec4(vC,1.);}`],
    // Hinchada: cada persona es un rectángulo de frente a la cámara con su foto en la hoja de figuras (CrowdAtlas); la cuenta es la misma que en FootballCrowdSprite.shader.
    fans: [`layout(location=0)in vec3 aP;layout(location=1)in vec3 aN;layout(location=2)in vec4 aC;layout(location=3)in vec2 aU;
uniform mat4 uVP;uniform mat4x3 uW;uniform vec3 uEye,uPitch;uniform vec4 uCrowd,uCheer,uMood,uGap,uGrid,uCell;uniform float uTime,uEconomy;uniform vec2 uGain;
out vec2 vA,vB;flat out mediump float vM;out mediump vec3 vC;
const float FRAMES=12.,TAU=6.2832;
vec2 cell(float look,float view,float frame,vec2 c){float i=(look*2.+view)*FRAMES+frame,r=floor((i+.5)/uGrid.x);return(vec2(i-r*uGrid.x,r)+c)*uGrid.zw;}
vec3 blend(vec3 a,vec3 b,float k){return k<=0.?a:k>=1.?b:vec3(a.z<.5?a.x:a.y,b.z<.5?b.x:b.y,k);}
float wide(float f){return f>1.5&&f<9.5?1.:0.;}
void main(){vec3 p=uW*vec4(aP,1.);float look=floor(aU.x*.5+.01),cx=aU.x-2.*look,flip=floor(aU.y*.5+.01),cy=aU.y-2.*flip,r=aN.z*.5+.5,ph=aC.a,seat=step(.5,aN.y);
vec2 d=max(abs(p.xz)-uPitch.xy-uPitch.z,0.),n=-sign(p.xz)*d/(length(d)+.001);
if(uGap.x*p.x>0.&&d.x<abs(uGap.x)&&abs(p.z-uGap.y)<uGap.z){gl_Position=vec4(2.,2.,2.,1.);return;}
bool e=abs(p.x)>uPitch.x+1.&&abs(p.z)<uPitch.y+8.;float a=e?(p.x<0.?uCrowd.x:uCrowd.y):uCrowd.z,beat=uMood.y;
float sector=(e?p.z:p.x)*.024+(d.x+d.y)*.035;beat-=sector;
float turn=fract(uTime*(.09+.07*r)+ph*7.),slow=smoothstep(0.,.06,turn)-smoothstep(.5,.56,turn);
vec3 s=seat>.5?vec3(10.,11.,slow):vec3(0.,1.,slow);
float kind=fract(ph*13.7),chantWeight=smoothstep(0.,.1,a-mix(.1,.3,seat)-.7*r);
if(chantWeight>0.){
float swing=.5-.5*cos(TAU*(beat+.14*ph));
vec3 chant=kind<.62?vec3(swing<.5?2.:3.,swing<.5?3.:4.,smoothstep(.15,.85,fract(swing*1.999))):kind<.8?vec3(5.,6.,smoothstep(.2,.8,.5-.5*cos(TAU*(2.*beat+.1*ph)))):vec3(7.,8.,smoothstep(.1,.9,swing));
s=blend(s,chant,chantWeight);}
s=blend(s,vec3(9.,1.,step(.6,kind)),smoothstep(0.,.1,uMood.x-.7*r));
float partyWeight=smoothstep(0.,.1,uCheer.w-.55*r), up=0.;
if(partyWeight>0.||uCrowd.w>0.){
float party=fract(uTime*(1.7+.6*r)+ph-sector), bounce=.5-.5*cos(TAU*party);
s=blend(s,vec3(7.,8.,smoothstep(.1,.9,bounce)),partyWeight);up=max(0.,sin(TAU*party))*.3*uCrowd.w;}
if(a>.55&&seat<.5)up+=abs(sin(3.1416*(beat*2.+.12*ph)))*.13*smoothstep(.55,.95,a);
float v=.3*(d.x*(p.x<0.?uCheer.x:uCheer.y)+d.y*uCheer.z)/(d.x+d.y+.001);p.xz-=sign(p.xz)*d*v;p.y+=up-.5*v*(d.x+d.y);
vec2 c=normalize(uEye.xz-p.xz+1e-4),right=vec2(-c.y,c.x);float sn=dot(n,right),front=dot(n,c),angle=.5+.24*(r-.5),a2=angle*angle;
float view=abs(sn)>front*angle*(1.+a2*(.333333+.133333*a2))?1.:0.;float mirror=view>.5?(sn<0.?-1.:1.):1.-2.*flip;
float big=max(wide(s.x)*step(s.z,.999),wide(s.y)*step(.001,s.z)),tall=.72+.15*(aN.x+1.);vec2 crop=vec2(mix(.6,1.,big),mix(mix(.84,.66,seat),1.,big));
float x=(cx-.5)*crop.x,y=cy*crop.y;vec2 at=vec2(.5+x*mirror,y);vA=cell(look,view,s.x,at);
if(uEconomy>.5&&dot(uEye-p,uEye-p)>42.*42.&&uCheer.w<.12){
if(s.z>=.5)vA=cell(look,view,s.y,at);vB=vA;vM=0.;
}else{vB=cell(look,view,s.y,at);vM=s.z;}
vec3 look3=normalize(p+vec3(0.,1.,0.)-uEye),lift=normalize(mix(vec3(0.,1.,0.),normalize(vec3(0.,1.,0.)-look3*look3.y),.5));
float high=(y*uCell.y-uCell.z)*tall,lean=.035*sin(uTime*(.8+.5*r)+ph*TAU)*(.4+a)*high;
p+=vec3(right.x,0.,right.y)*(x*uCell.x*tall*(.95+.13*fract(ph*5.3))+lean)+lift*high;
vC=aC.rgb*1.2*uGain.x*mix(.46,1.08,clamp(high*.5,0.,1.1));gl_Position=uVP*vec4(p,1.);}`,
    `uniform sampler2D uT;in highp vec2 vA,vB;flat in float vM;in vec3 vC;out vec4 o;
void main(){vec4 c=vM<=0.?texture(uT,vA):vM>=1.?texture(uT,vB):mix(texture(uT,vA),texture(uT,vB),vM);if(c.a<.35)discard;o=vec4(c.rgb/c.a*vC,clamp((c.a-.5)/max(fwidth(c.a),.0001)+.5,0.,1.));}`],
    // Telas de la hinchada (ClothSheet): ondean, van y vienen en su mástil y el telón se despliega; la cuenta es la misma que en FootballCloth.shader.
    cloth: [`layout(location=0)in vec3 aP;layout(location=1)in vec3 aN;layout(location=2)in vec4 aC;layout(location=3)in vec2 aU;
uniform mat4 uVP;uniform mat4x3 uW;uniform vec3 uPitch;uniform vec4 uCrowd,uCheer,uMood;uniform vec2 uGain;out vec2 vU;out mediump float vS;
const float TAU=6.2832;
void main(){vec3 p=uW*vec4(aP,1.),n=normalize(aN+1e-6);float id=floor(aU.x*.5+.01),ph=fract(id*.618),w=uMood.z,amp=aC.r*.5,k=aC.g*4.,y=aC.b*5.;vU=vec2(aU.x-2.*id,aU.y);
vec2 d=max(abs(p.xz)-uPitch.xy-uPitch.z,0.);bool e=abs(p.x)>uPitch.x+1.&&abs(p.z)<uPitch.y+8.;float a=max(e?(p.x<0.?uCrowd.x:uCrowd.y):uCrowd.z,uCheer.w),f,U=min(uMood.w,1.)*1.02,V=max(uMood.w-1.,0.)*1.02;
if(aC.a<.985){float s=clamp(aC.a,V,U);p+=normalize(e?vec3(-sign(p.x)*1.1,-.55,0.):vec3(0.,-.55,-sign(p.z)*1.1))*((s-aC.a)/.98*aC.b*20.);
amp*=smoothstep(0.,.07,U-aC.a)*smoothstep(0.,.07,aC.a-V+.035*step(V,.001));f=TAU*(k-w*.55+ph);}
else if(aC.b>.002){float x=k*(mod(id,2.)*2.-1.),g=mix(.13,.5,a)*sin(TAU*(w*.33+ph))+.05*sin(TAU*(w*.87+ph*3.))+(ph-.5)*.24,q=aC.a<.998?1.-smoothstep(.1,.4,U)*(1.-smoothstep(.6,.9,V)):1.,c=cos(g)*q,s=sin(g)*q;
p+=vec3(abs(n.z),0.,abs(n.x))*(x*c-y*s-x);p.y+=x*s+y*c-y;f=TAU*(k/1.3-w*1.7+ph);amp*=.7+.6*a;}
else f=TAU*(k-w*.6+ph);
float v=.3*(d.x*(p.x<0.?uCheer.x:uCheer.y)+d.y*uCheer.z)/(d.x+d.y+.001)*step(.002,aC.b)*step(.985,aC.a);p.xz-=sign(p.xz)*d*v;p.y-=.5*v*(d.x+d.y);
p+=n*(amp*(.75*sin(f)+.25*sin(f*2.3+ph*9.)));f=cos(f);vS=1.06*uGain.x*(1.-min(amp*2.6,.36)*(f>0.?f:f*.25));gl_Position=uVP*vec4(p,1.);}`,
    `uniform sampler2D uT;in highp vec2 vU;in float vS;out vec4 o;void main(){o=vec4(texture(uT,vU).rgb*vS,1.);}`],
    shadow: [`layout(location=0)in vec3 aP;layout(location=7)in vec2 aB;layout(location=8)in float aW;uniform mat4 uVP;uniform vec4 uB[72];uniform vec3 uL;out float vHeight;
void main(){int a=int(aB.x)*3,b=int(aB.y)*3;vec4 q=vec4(aP,1.);float w=aW,k=1.-aW;
vec3 p=vec3(dot(uB[a]*w+uB[b]*k,q),dot(uB[a+1]*w+uB[b+1]*k,q),dot(uB[a+2]*w+uB[b+2]*k,q));
vHeight=max(p.y-.015,0.);p-=uL*(vHeight/max(uL.y,.25));p.y=.015;gl_Position=uVP*vec4(p,1.);}`,
    `uniform float uDark;in float vHeight;out vec4 o;void main(){o=vec4(.025,.06,.045,mix(.47,.26,smoothstep(0.,1.8,vHeight))*uDark);}`],
    softShadow: [`uniform mat4 uVP;uniform vec3 uL;uniform vec4 uFeet[64];out vec2 vP;out float vFade;
void main(){
vec4 foot=uFeet[gl_InstanceID];vec2 q=vec2((gl_VertexID&1)==0?-1.:1.,gl_VertexID<2?-1.:1.);
vec2 along=normalize(uL.xz+vec2(.001,0.)),across=vec2(-along.y,along.x);
float height=max(foot.y,0.), stretch=clamp(length(uL.xz)/max(uL.y,.32),.25,2.0);
vec2 ground=foot.xz+across*(q.x*(.31+.08*height))+along*(q.y*(.43+.22*stretch+.12*height)-(.17+height)*stretch);
vP=q;vFade=foot.w/(1.+height*.65);gl_Position=uVP*vec4(ground.x,.018,ground.y,1.);
}`,
    `uniform float uDark;in vec2 vP;in float vFade;out vec4 o;
void main(){float a=1.-smoothstep(.16,1.,dot(vP,vP));o=vec4(.025,.06,.045,.43*uDark*vFade*a);}`],
    // Jugadores: misma luz, tela, piel y decales que FootballPlayer.shader.
    player: [`layout(location=0)in vec3 aP;layout(location=1)in vec4 aN;layout(location=2)in vec4 aC;layout(location=3)in vec2 aM;layout(location=4)in vec3 aD;layout(location=5)in vec4 aI;layout(location=6)in vec4 aK;
layout(location=7)in vec2 aB;layout(location=8)in float aW;layout(location=9)in vec2 aT;uniform mat4 uVP;uniform vec4 uB[72],uS[5];uniform vec4 uC;uniform vec3 uEye;uniform float uDirt;
out mediump vec4 vC;out vec3 vN;out vec3 vV;out mediump float vDirt;out float vFold;out highp vec2 vCloth;out mediump vec2 vM;out vec2 vT;out vec3 vD;out mediump vec3 vI;out mediump vec3 vK;
void main(){int a=int(aB.x)*3,b=int(aB.y)*3;vec4 q=vec4(aP,1.);float w=aW,k=1.-aW;
vec4 x=uB[a]*w+uB[b]*k,y=uB[a+1]*w+uB[b+1]*k,z=uB[a+2]*w+uB[b+2]*k;vec3 p=vec3(dot(x,q),dot(y,q),dot(z,q));
vN=vec3(dot(x.xyz,aN.xyz),dot(y.xyz,aN.xyz),dot(z.xyz,aN.xyz));float L=fract(aM.x)*step(1.,aM.y)*step(.6,aC.a)*step(aC.a,.9);
if(L>0.){int c=int(aM.x);vec3 r=vec3(aN.w,aK.w*2.-1.,aI.w/127.),n=normalize(vec3(dot(x.xyz,r),dot(y.xyz,r),dot(z.xyz,r))),d=uS[c].xyz*L;if(c==0)d+=vec3(n.z,0.,-n.x)*(.16*uS[2].w*L);
float o=dot(d,n),A=uS[0].w*L*(.35+.65*smoothstep(-.01,.03,o)),f=uS[1].w+aP.y*27.+aP.x*8.+aP.z*5.;p+=d-n*(min(o,0.)*.92)+n*(A*(.5+.5*sin(f)));vN=normalize(vN)+vec3(0.,1.,0.)*(max(o,0.)*3.5-A*13.5*cos(f));}
gl_Position=uVP*vec4(p,1.);vV=uEye-p;vC=vec4(aC.rgb*uC.rgb,aC.a);
float low=clamp(1.-p.y/.75,0.,1.),n=fract(sin(dot(floor(p.xz*7.),vec2(12.9898,78.233)))*43758.5453);vDirt=clamp(low*low*uDirt*(.6+.4*n),0.,1.);
vCloth=vec2(aP.x+aP.z*.63,aP.y);vFold=aP.y*34.+aP.x*20.4+sin(aP.z*17.)*1.5;vM=vec2(aM.x*step(.9,aC.a),fract(aM.y));vT=aT;vD=aD;vI=aI.xyz;vK=aK.xyz;}`,
    `${LIGHT}uniform float uRim,uSweat;uniform sampler2D uAtlas,uFace,uNames,uDetail,uCrests;
in vec4 vC;in highp vec3 vN;in highp vec3 vV;in float vDirt;in highp float vFold;in highp vec2 vCloth;in vec2 vM;in highp vec2 vT;in highp vec3 vD;in vec3 vI;in vec3 vK;out vec4 o;
vec3 ring(vec3 k){return dot(k,vec3(.299,.587,.114))>.5?vec3(.05):vec3(.97);}
float at(sampler2D t,highp vec2 u){return textureLod(t,u,0.).r;}
void main(){highp vec3 N=normalize(vN),p1=-dFdx(vV),p2=-dFdy(vV);highp vec2 u1=dFdx(vT),u2=dFdy(vT),c1=dFdx(vD.xy),c2=dFdy(vD.xy);vec3 n=N,v=normalize(vV),along=vec3(0.,1.,0.),al=vC.rgb;
float id=vC.a,fabric=step(.6,id)*step(id,.9),boots=step(.4,id)*step(id,.6),hair=step(id,.4),skin=step(.9,id),occ=1.,f=vD.z;
if(vT.x>0.){vec3 d=textureGrad(uDetail,vT,u1,u2).rgb;vec2 t=d.rg*2.-1.;float back=smoothstep(0.,.25,-dot(N,v));occ=d.b*(1.-.7*back);highp vec3 a=cross(p2,N),b=cross(N,p1);highp float s=sign(dot(p1,a));
highp vec3 T=(a*u1.x+b*u2.x)*s,B=(a*u1.y+b*u2.y)*s;highp float k=inversesqrt(max(max(dot(T,T),dot(B,B)),1e-24));along=normalize(B*k+1e-5);
n=normalize(T*(k*t.x)+B*(k*t.y)+N*sqrt(max(1.-dot(t,t),.05)));
if(f>4.5){al=mix(al,vK,vD.x);hair=vD.x;skin-=hair;}else if(f>3.5){vec3 m=textureGrad(uDetail,vT+vec2(.25,0.),u1,u2).rgb;float g=smoothstep(vD.y,vD.y+.25+(1.-vD.x)*.6,m.b)*vD.x;
al=mix(al,al*vec3(.86,.64,.62),m.g);al=mix(al,vK,g);al=mix(al,vK*.6,m.r*.9);hair=max(g,m.r)*skin;skin-=hair;occ*=1.-.3*g*hair;}}
float ndl=dot(n,uL),fm=vM.y+step(vM.y,.0001);vec3 sky=mix(vec3(.72,.84,.68),vec3(1.16,1.17,1.24),n.y*.5+.5);
float wr=clamp((ndl+.5)/1.5,0.,1.);vec3 diffuse=mix(vec3(1.),wr*.95*mix(1.,occ,.6)+.3*occ*sky,uAmt)+(1.-wr)*fabric*.17*uAmt;
// El tejido se atenúa al alejarse para que no parpadee en la toma general.
highp vec2 threads=vCloth*310.;
float threadFade=1.-smoothstep(.85,2.8,max(fwidth(threads.x),fwidth(threads.y)));
float weave=(.5+.5*sin(threads.x)*sin(threads.y))*threadFade;
float creases=.5+.5*sin(vFold+.55*sin(vCloth.y*16.));
float fold=1.-fabric*uAmt*(.095*fm*creases+.055*weave);
float term=clamp(1.-abs(ndl),0.,1.)*skin*.18*uAmt;vec3 h=normalize(uL+v);float nh=max(clamp(dot(n,h),0.,1.),.001);
float ss=clamp(.3+vM.x*uSweat*.25,0.,1.),sp=skin*pow(nh,mix(6.,60.,ss))*ss*.45+skin*vM.x*uSweat*pow(nh,40.)*.35;
float spec=(boots*pow(nh,48.)*.7+hair*(vT.x>0.?pow(max(1.-dot(along,h)*dot(along,h),.001),24.)*.2:pow(nh,10.)*.22)+sp+.045*fabric*pow(nh,9.))*uAmt*step(0.,ndl)*occ;
float edge=pow(max(1.-clamp(abs(dot(n,v)),0.,1.),.001),3.5)*uRim;
if(f>3.5){}else if(f>2.5){highp vec2 r=vec2(vD.x,vD.y-.15);float d=abs(fract(atan(r.x,r.y)*6.3)-.5)*2.,g=1.-smoothstep(.42,.62,d),w=.5+.5*sin(length(r)*480.);al=mix(al,vK*mix(.7,1.15,w),g*.95);}
else if(f>1.5){highp vec2 u=vD.xy;if(u.x>0.&&u.x<1.&&u.y>0.&&u.y<1.){float q=floor(vI.z+.5);vec4 t=textureLod(uFace,(u+vec2(mod(q,2.),floor(q*.5)))*.5,0.);float e=step(.45,u.y);
vec3 c=mix(al,al*vec3(.8,.56,.54),t.g*(1.-e));c=mix(c,vec3(.93,.92,.88),t.g*e*.95);c=mix(c,vec3(.2,.12,.07),clamp(t.b*1.7,0.,1.));
c=mix(c,vec3(.03),smoothstep(.8,1.,t.b));c=mix(c,vK*.85,t.r*.9);al=c*(1.-(t.a-.05)*.6);}}
else if(abs(f)>.95){highp vec2 p=vD.xy;float cell=-1.;highp float x=0.;
if(f<0.){if(vI.x>=-.5){cell=p.x<.5?vI.x:vI.y;x=fract(p.x*2.);}else if(p.x>=.25&&p.x<=.75){cell=vI.y;x=(p.x-.25)*2.;}}else if(vI.z>=-.5&&p.x>=0.&&p.x<=1.&&p.y>=0.&&p.y<=1.){highp float q=floor(vI.z+.5);highp vec2 k=vec2(.25,.5);vec4 t=textureGrad(uCrests,(vec2(mod(q,4.),floor(q*.25))+p*.9375+.03125)*k,c1*k*.9375,c2*k*.9375);al=mix(al,t.rgb,t.a);}
if(f<0.&&vI.z>=-.5){highp vec2 u=vec2((p.x-.5)/2.25+.5,(p.y-1.)/.23);if(u.x>=0.&&u.x<=1.&&u.y>=0.&&u.y<=1.){u.y=(floor(vI.z+.5)+u.y)/32.;
highp float a=.9/128.,b=.9/320.;float c=at(uNames,u),r=max(max(at(uNames,u+vec2(a,0.)),at(uNames,u-vec2(a,0.))),max(at(uNames,u+vec2(0.,b)),at(uNames,u-vec2(0.,b))));
al=mix(al,ring(vK),smoothstep(.2,.5,r)*.94);al=mix(al,vK,smoothstep(.35,.6,c)*.94);}}
if(cell>=-.5&&p.x>=0.&&p.x<=1.&&p.y>=-.05&&p.y<=1.){cell=floor(cell+.5);highp vec2 u=(vec2(mod(cell,4.),floor(cell*.25))+vec2(x,p.y)*.875+.0625)*.25;highp float a=2.4/256.;
float c=at(uAtlas,u),r=max(max(at(uAtlas,u+vec2(a,0.)),at(uAtlas,u-vec2(a,0.))),max(at(uAtlas,u+vec2(0.,a)),at(uAtlas,u-vec2(0.,a))));
al=mix(al,ring(vK),smoothstep(.3,.55,r)*.94);al=mix(al,vK,smoothstep(.42,.58,c)*.94);}}
vec3 c=mix(al,vec3(.22,.17,.1),vDirt)*diffuse*fold+vC.rgb*vec3(.85,.25,.15)*term+vec3(spec)+vec3(1.,.97,.9)*edge*.22*(1.-skin)+vec3(1.,.58,.38)*edge*.3*skin;
o=vec4(mix(c,.78+.22*(1.-exp((.78-c)/.22)),step(.78,c)),1.);}`],
    trail: [`layout(location=0)in vec3 aP;uniform mat4 uVP;void main(){gl_Position=uVP*vec4(aP,1.);}`, `uniform vec4 uC;out vec4 o;void main(){o=vec4(uC.rgb,1.);}`],
    blit: [QUAD, `uniform sampler2D uT;in vec2 vU;out vec4 o;void main(){o=vec4(texture(uT,vU).rgb,1.);}`],
    // Tres lecturas y un realce acotado: recupera contraste al ampliar el campo y no toca la interfaz.
    detailBlit: [QUAD, `uniform sampler2D uT;uniform highp vec2 uTexel;in highp vec2 vU;out vec4 o;
void main(){
vec3 c=texture(uT,vU).rgb;highp vec2 d=uTexel*vec2(.86,.67);
vec3 a=texture(uT,vU-d).rgb,b=texture(uT,vU+d).rgb;
vec3 lo=min(c,min(a,b)),hi=max(c,max(a,b));
vec3 edge=hi-lo, change=clamp(.48*(c-.5*(a+b)),vec3(-.045),vec3(.045));
float span=max(edge.r,max(edge.g,edge.b));
float strong=smoothstep(.24,.65,span);
vec3 edgeBlend=clamp(.16*(.5*(a+b)-c),vec3(-.075),vec3(.075));
o=vec4(clamp(c+change*(1.-strong)+edgeBlend*strong,max(vec3(0.),lo-.018),min(vec3(1.),hi+.018)),1.);
}`],
    ui: [`layout(location=0)in vec2 aP;layout(location=1)in vec2 aU;layout(location=2)in vec4 aC;layout(location=3)in int aS;uniform vec2 uR;out vec2 vU;out vec4 vC;flat out int vS;
void main(){gl_Position=vec4(aP*uR-1.,0.,1.);vU=aU;vC=aC;vS=aS;}`,
    `uniform sampler2D uT[8];in highp vec2 vU;in vec4 vC;flat in int vS;out vec4 o;
void main(){int s=vS&15;vec4 t;if(s==0)t=texture(uT[0],vU);else if(s==1)t=texture(uT[1],vU);else if(s==2)t=texture(uT[2],vU);else if(s==3)t=texture(uT[3],vU);
else if(s==4)t=texture(uT[4],vU);else if(s==5)t=texture(uT[5],vU);else if(s==6)t=texture(uT[6],vU);else t=texture(uT[7],vU);
o=vS>15?vec4(vC.rgb,vC.a*t.r):vC*t;}`]
  };

  function program(name) {
    const [vs, fs] = SOURCES[name], p = gl.createProgram();
    for (const [type, src] of [[gl.VERTEX_SHADER, '#version 300 es\nprecision highp float;precision highp int;' + vs], [gl.FRAGMENT_SHADER, '#version 300 es\nprecision mediump float;precision mediump int;' + fs]]) {
      const s = gl.createShader(type);
      gl.shaderSource(s, src); gl.compileShader(s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS) && !gl.isContextLost()) throw new Error(name + ': ' + gl.getShaderInfoLog(s));
      gl.attachShader(p, s);
    }
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS) && !gl.isContextLost()) throw new Error(name + ': ' + gl.getProgramInfoLog(p));
    const u = {};
    for (let i = gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS) - 1; i >= 0; i--) { const n = gl.getActiveUniform(p, i).name; u[n.replace('[0]', '')] = gl.getUniformLocation(p, n); }
    return { p, u, stamp: -1 };
  }

  // ---------------------------------------------------------------- Texturas y destinos
  function texture(filter, clamp) {
    const t = gl.createTexture();
    gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t); params(filter, clamp);
    return t;
  }
  function params(filter, clamp, detail = 2) {
    const T = gl.TEXTURE_2D;
    gl.texParameteri(T, gl.TEXTURE_MIN_FILTER, filter === 0 ? gl.NEAREST : filter === 2 ? gl.LINEAR_MIPMAP_LINEAR : gl.LINEAR);
    gl.texParameteri(T, gl.TEXTURE_MAG_FILTER, filter === 0 ? gl.NEAREST : gl.LINEAR);
    gl.texParameteri(T, gl.TEXTURE_WRAP_S, clamp ? gl.CLAMP_TO_EDGE : gl.REPEAT);
    gl.texParameteri(T, gl.TEXTURE_WRAP_T, clamp ? gl.CLAMP_TO_EDGE : gl.REPEAT);
    if (aniso && filter === 2) gl.texParameterf(T, aniso.TEXTURE_MAX_ANISOTROPY_EXT, Math.min(anisoLimit, Math.max(2, detail)));
  }
  function target(w, h, n, mips) {
    n = Math.min(n, gl.getParameter(gl.MAX_SAMPLES));
    const t = { w, h, n, mips, tex: texture(mips ? 2 : 1, 1), fbo: gl.createFramebuffer(), rb: [], ms: null };
    gl.texStorage2D(gl.TEXTURE_2D, mips ? 1 + Math.floor(Math.log2(Math.max(w, h))) : 1, gl.RGBA8, w, h);
    const depth = fbo => {
      const d = gl.createRenderbuffer(); t.rb.push(d);
      gl.bindFramebuffer(gl.FRAMEBUFFER, fbo); gl.bindRenderbuffer(gl.RENDERBUFFER, d);
      if (n > 1) gl.renderbufferStorageMultisample(gl.RENDERBUFFER, n, gl.DEPTH24_STENCIL8, w, h); else gl.renderbufferStorage(gl.RENDERBUFFER, gl.DEPTH24_STENCIL8, w, h);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_STENCIL_ATTACHMENT, gl.RENDERBUFFER, d);
    };
    if (n > 1) {
      t.ms = gl.createFramebuffer(); depth(t.ms);
      const c = gl.createRenderbuffer(); t.rb.push(c);
      gl.bindRenderbuffer(gl.RENDERBUFFER, c); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, n, gl.RGBA8, w, h);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, c);
    } else depth(t.fbo);
    gl.bindFramebuffer(gl.FRAMEBUFFER, t.fbo);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.tex, 0);
    return t;
  }
  // Una imagen que ya no se vuelve a dibujar se queda solo con la textura: la profundidad y las muestras pesan varias veces más.
  function seal(t) { gl.deleteFramebuffer(t.fbo); if (t.ms) gl.deleteFramebuffer(t.ms); t.rb.forEach(r => gl.deleteRenderbuffer(r)); t.fbo = t.ms = null; t.rb = []; }
  function freeTarget(t) { if (!t) return; seal(t); gl.deleteTexture(t.tex); }

  // ---------------------------------------------------------------- Letras
  const ATLAS = 2048, PAD = 2;
  let pen, penSize = 0, rowX = 0, rowY = 0, rowH = 0, full = false;
  const FACES = ['P0', 'P1', 'P2'];
  const fontOf = (face, style, px) => (style & 2 ? 'italic ' : '') + (style & 1 ? 'bold ' : '') + px + 'px ' + FACES[face] + ', sans-serif';
  function penFor(size) {
    if (!pen || size > penSize) { penSize = Math.max(256, size); const c = document.createElement('canvas'); c.width = c.height = penSize; pen = c.getContext('2d', { willReadFrequently: true }); }
    return pen;
  }
  function advance(face, style, code) { const c = penFor(256); c.font = fontOf(face, style, 100); return c.measureText(String.fromCharCode(code)).width / 100; }
  function glyph(face, style, px, code, into) {
    const c = penFor(px * 3 | 0), s = String.fromCharCode(code), out = into >> 2;
    c.font = fontOf(face, style, px);
    const m = c.measureText(s), l = Math.ceil(m.actualBoundingBoxLeft) + 1, r = Math.ceil(m.actualBoundingBoxRight) + 1, a = Math.ceil(m.actualBoundingBoxAscent) + 1, d = Math.ceil(m.actualBoundingBoxDescent) + 1;
    const w = l + r, h = a + d, F = heap.f32();
    F.fill(0, out, out + 8);
    if (w <= 2 || h <= 2) return;
    if (rowX + w + PAD > ATLAS) { rowX = 0; rowY += rowH + PAD; rowH = 0; }
    if (rowY + h + PAD > ATLAS) { full = true; return; }
    c.clearRect(0, 0, w, h); c.fillStyle = '#fff'; c.textBaseline = 'alphabetic'; c.fillText(s, l, a);
    const img = c.getImageData(0, 0, w, h).data, px8 = new Uint8Array(w * h);
    for (let i = 0; i < px8.length; i++) px8[i] = img[i * 4 + 3];
    gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, atlas); gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
    gl.texSubImage2D(gl.TEXTURE_2D, 0, rowX, rowY, w, h, gl.RED, gl.UNSIGNED_BYTE, px8);
    F[out] = rowX / ATLAS; F[out + 1] = rowY / ATLAS; F[out + 2] = (rowX + w) / ATLAS; F[out + 3] = (rowY + h) / ATLAS;
    F[out + 4] = -l; F[out + 5] = -d; F[out + 6] = w; F[out + 7] = h;
    rowX += w + PAD; rowH = Math.max(rowH, h);
  }
  function resetGlyphs() { rowX = rowY = rowH = 0; full = false; }

  // ---------------------------------------------------------------- Fotograma
  const cam = { vp: new Float32Array(16), eye: new Float32Array(3), stamp: 0 }, G = { rim: 0, dirt: 0, sweat: 0, shadow: 0, amt: 0, time: 0, light: null, crowd: null, pitch: null, mood: null, gap: null, atlas: 0, face: 0, names: 0, detail: 0, crests: 0 };
  const SOLID = ['unlit', 'lit', 'sprite', 'unlit', 'lit', 'fans', 'cloth'], EXTRA = [0, 0, 0, 14, 0, 8, 0]; // programa de cada clase de material y cuántos números propios manda
  let current = null, boundTex = null;
  const bodies = [], shadowFeet = new Float32Array(64 * 4), uiTextures = new Int32Array(8), uiSamplers = new Int32Array([0, 1, 2, 3, 4, 5, 6, 7]);
  function use(name) {
    const p = P[name] ||= program(name);
    if (current !== p) { gl.useProgram(p.p); current = p; }
    if (p.stamp !== cam.stamp) {
      p.stamp = cam.stamp;
      const u = p.u;
      gl.uniformMatrix4fv(u.uVP, false, cam.vp);
      if (u.uL) gl.uniform3f(u.uL, G.light[0], G.light[1], G.light[2]);
      if (u.uAmt) gl.uniform1f(u.uAmt, G.amt);
      if (u.uEye) gl.uniform3fv(u.uEye, cam.eye);
      if (u.uCrowd) { gl.uniform4fv(u.uCrowd, G.crowd); gl.uniform3f(u.uPitch, G.pitch[0], G.pitch[1], G.pitch[2]); gl.uniform4fv(u.uCheer, G.cheer); gl.uniform1f(u.uTime, G.time); if (u.uMood) gl.uniform4fv(u.uMood, G.mood); if (u.uGap) gl.uniform4fv(u.uGap, G.gap); }
      if (u.uRim) { gl.uniform1f(u.uRim, G.rim); gl.uniform1f(u.uSweat, G.sweat); gl.uniform1i(u.uAtlas, 1); gl.uniform1i(u.uFace, 2); gl.uniform1i(u.uNames, 3); gl.uniform1i(u.uDetail, 4); gl.uniform1i(u.uCrests, 5); }
      if (u.uEconomy) gl.uniform1f(u.uEconomy, samples === 1 && scale <= .84 ? 1 : 0);
      if (u.uDirt) gl.uniform1f(u.uDirt, G.dirt);
      if (u.uDark) gl.uniform1f(u.uDark, Math.abs(G.shadow));
      if (u.uT) gl.uniform1i(u.uT, 0);
    }
    return p.u;
  }
  const texOf = id => id === 0 ? white : id < 0 ? atlas : targets.has(id) ? targets.get(id).tex : textures.get(id)?.t || white;
  function bind(unit, id) { gl.activeTexture(gl.TEXTURE0 + unit); gl.bindTexture(gl.TEXTURE_2D, texOf(id)); }

  function finish(t) {
    // Termina una cámara: junta las muestras del suavizado en la textura.
    if (!t) return;
    if (t.mips && !t.ms) { gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t.tex); gl.generateMipmap(gl.TEXTURE_2D); boundTex = null; }
    if (!t.ms) { gl.invalidateFramebuffer(gl.FRAMEBUFFER, [gl.DEPTH_STENCIL_ATTACHMENT]); return; } // la profundidad ya no se usa: que la placa del teléfono no la copie a la memoria
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, t.ms); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, t.fbo);
    gl.blitFramebuffer(0, 0, t.w, t.h, 0, 0, t.w, t.h, gl.COLOR_BUFFER_BIT, gl.NEAREST);
    gl.invalidateFramebuffer(gl.READ_FRAMEBUFFER, [gl.COLOR_ATTACHMENT0, gl.DEPTH_STENCIL_ATTACHMENT]);
    if (t.mips) { gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t.tex); gl.generateMipmap(gl.TEXTURE_2D); boundTex = null; }
  }

  function scene(at, count) {
    const I = heap.i32(), F = heap.f32(), end = at + count;
    let k = at, open = null, drewScreen = false;
    current = null;
    while (k < end) {
      const op = I[k++];
      if (op === 2) {
        G.rim = F[k]; G.dirt = F[k + 1]; G.sweat = F[k + 2]; G.shadow = F[k + 3]; G.amt = F[k + 4]; G.time = F[k + 5];
        G.light = F.subarray(k + 6, k + 10); G.crowd = F.subarray(k + 10, k + 14); G.pitch = F.subarray(k + 14, k + 18); G.cheer = F.subarray(k + 18, k + 22); G.mood = F.subarray(k + 22, k + 26); G.gap = F.subarray(k + 26, k + 30); G.atlas = I[k + 30]; G.face = I[k + 31]; G.names = I[k + 32]; G.detail = I[k + 33]; G.crests = I[k + 34]; k += 35;
      } else if (op === 1) {
        finish(open);
        const id = I[k], clear = I[k + 1];
        if (id) open = targets.get(id);
        else {
          const w = Math.max(1, Math.round(W * scale)), h = Math.max(1, Math.round(H * scale));
          if (!screenTarget || screenTarget.w !== w || screenTarget.h !== h || screenTarget.want !== samples) { freeTarget(screenTarget); screenTarget = target(w, h, samples); screenTarget.want = samples; }
          open = screenTarget; drewScreen = true;
        }
        gl.bindFramebuffer(gl.FRAMEBUFFER, open.ms || open.fbo); gl.viewport(0, 0, open.w, open.h);
        gl.disable(gl.BLEND); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.stencilMask(255);
        gl.clearColor(F[k + 2], F[k + 3], F[k + 4], F[k + 5]);
        gl.clear((clear ? gl.COLOR_BUFFER_BIT : 0) | gl.DEPTH_BUFFER_BIT | gl.STENCIL_BUFFER_BIT);
        cam.vp.set(F.subarray(k + 6, k + 22)); cam.eye.set(F.subarray(k + 22, k + 25)); cam.stamp++; bodies.length = 0; k += 25;
        bind(1, G.atlas); bind(2, G.face); bind(3, G.names); bind(4, G.detail); bind(5, G.crests); boundTex = null;
      } else if (op === 3) {
        const m = meshes.get(I[k]), kind = I[k + 3], u = use(SOLID[kind]), tex = I[k + 4];
        if (kind === 2) { gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false); }
        if (u.uC) gl.uniform4f(u.uC, F[k + 5], F[k + 6], F[k + 7], F[k + 8]);
        if (u.uGain) { gl.uniform2f(u.uGain, F[k + 9], F[k + 10]); if (u.uBounce) gl.uniform1f(u.uBounce, kind === 1 ? 1 : 0); }
        if (u.uST) gl.uniform4f(u.uST, F[k + 11], F[k + 12], F[k + 13], F[k + 14]);
        gl.uniformMatrix4x3fv(u.uW, false, F, k + 15, 12);
        if (u.uT && boundTex !== tex) { bind(0, tex); boundTex = tex; }
        if (kind === 3) gl.uniform4f(u.uC, F[k + 27], F[k + 28], F[k + 29], 1);
        if (kind === 5) { gl.uniform4f(u.uGrid, F[k + 27], F[k + 28], F[k + 29], F[k + 30]); gl.uniform4f(u.uCell, F[k + 31], F[k + 32], F[k + 33], F[k + 34]); if (open.ms) gl.enable(gl.SAMPLE_ALPHA_TO_COVERAGE); }
        gl.bindVertexArray(m.vao); gl.drawElements(gl.TRIANGLES, I[k + 2], m.type, I[k + 1] * m.size);
        if (kind === 2) { gl.disable(gl.BLEND); gl.depthMask(true); }
        if (kind === 5) gl.disable(gl.SAMPLE_ALPHA_TO_COVERAGE);
        k += 27 + EXTRA[kind];
      } else if (op === 4) { bodies.push(k); k += 27 + I[k + 6]; }
      else if (op === 6) {
        if (Math.abs(G.shadow) > .01) {
          gl.enable(gl.BLEND); gl.blendFuncSeparate(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA, gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false); gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(-1, -1);
          gl.enable(gl.STENCIL_TEST); gl.stencilFunc(gl.NOTEQUAL, 1, 255); gl.stencilOp(gl.KEEP, gl.KEEP, gl.REPLACE);
          let feet = 0;
          for (const b of bodies) {
            const x = F[b + 10], y = F[b + 14], z = F[b + 18];
            const dx = cam.eye[0] - x, dy = cam.eye[1] - y, dz = cam.eye[2] - z;
            const distance = dx * dx + dy * dy + dz * dz;
            const soft = G.shadow < 0 ? 1 : Math.max(0, Math.min(1, (distance - 19 * 19) / (25 * 25 - 19 * 19)));
            if (soft < 1) {
              const m = meshes.get(I[b]), u = use('shadow');
              gl.uniform1f(u.uDark, G.shadow * (1 - soft));
              gl.uniform4fv(u.uB, F, b + 7, I[b + 6]); gl.bindVertexArray(m.vao); gl.drawElements(gl.TRIANGLES, I[b + 1], m.type, 0);
            }
            if (soft > 0 && feet < shadowFeet.length / 4) {
              const i = feet++ * 4;
              shadowFeet[i] = x; shadowFeet[i + 1] = y; shadowFeet[i + 2] = z; shadowFeet[i + 3] = soft;
            }
          }
          if (feet) {
            const u = use('softShadow');
            // Las elipses ya incluyen un borde difuso; permiten un solapado suave entre compañeros.
            gl.disable(gl.STENCIL_TEST); gl.uniform4fv(u.uFeet, shadowFeet, 0, feet * 4); gl.bindVertexArray(null);
            gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, feet);
          }
          gl.disable(gl.STENCIL_TEST); gl.disable(gl.POLYGON_OFFSET_FILL); gl.disable(gl.BLEND); gl.depthMask(true);
        }
        const u = use('player');
        for (const b of bodies) { const m = meshes.get(I[b]); gl.uniform4f(u.uC, F[b + 2], F[b + 3], F[b + 4], F[b + 5]); gl.uniform4fv(u.uB, F, b + 7, I[b + 6]); gl.uniform4fv(u.uS, F, b + 7 + I[b + 6], 20); gl.bindVertexArray(m.vao); gl.drawElements(gl.TRIANGLES, I[b + 1], m.type, 0); }
        bodies.length = 0;
      } else if (op === 5) {
        // Estela: una cinta de frente a la cámara.
        const n = I[k], v = new Float32Array(n * 6), q = k + 5;
        for (let i = 0; i < n; i++) {
          const a = q + Math.max(0, i - 1) * 4, b = q + Math.min(n - 1, i + 1) * 4, p = q + i * 4, x = F[p], y = F[p + 1], z = F[p + 2], w = F[p + 3] * .5;
          const tx = F[b] - F[a], ty = F[b + 1] - F[a + 1], tz = F[b + 2] - F[a + 2], ex = cam.eye[0] - x, ey = cam.eye[1] - y, ez = cam.eye[2] - z;
          let sx = ty * ez - tz * ey, sy = tz * ex - tx * ez, sz = tx * ey - ty * ex; const l = w / (Math.hypot(sx, sy, sz) || 1); sx *= l; sy *= l; sz *= l;
          v.set([x + sx, y + sy, z + sz, x - sx, y - sy, z - sz], i * 6);
        }
        const u = use('trail'); gl.uniform4f(u.uC, F[k + 1], F[k + 2], F[k + 3], F[k + 4]);
        gl.bindVertexArray(trail.vao); gl.bindBuffer(gl.ARRAY_BUFFER, trail.vb); gl.bufferData(gl.ARRAY_BUFFER, v, gl.STREAM_DRAW); gl.drawArrays(gl.TRIANGLE_STRIP, 0, n * 2);
        k += 5 + n * 4;
      } else throw new Error('orden desconocida ' + op);
    }
    finish(open);
    return drewScreen;
  }

  // Cuánto tarda la placa de video en un fotograma. Solo se mide mientras alguien lo pregunta (la prueba de rendimiento o el panel de depuración) y si el navegador lo permite.
  const clock = { ext: undefined, asked: 0, open: null, waiting: [], ms: 0 };
  function startClock() {
    if (!clock.asked || clock.waiting.length > 4) return;
    clock.asked--; if (clock.ext === undefined) clock.ext = gl.getExtension('EXT_disjoint_timer_query_webgl2');
    if (clock.ext) gl.beginQuery(clock.ext.TIME_ELAPSED_EXT, clock.open = gl.createQuery());
  }
  function stopClock() {
    if (clock.open) { gl.endQuery(clock.ext.TIME_ELAPSED_EXT); clock.waiting.push(clock.open); clock.open = null; }
    while (clock.waiting.length && gl.getQueryParameter(clock.waiting[0], gl.QUERY_RESULT_AVAILABLE)) {
      const q = clock.waiting.shift(); if (!gl.getParameter(clock.ext.GPU_DISJOINT_EXT)) clock.ms = gl.getQueryParameter(q, gl.QUERY_RESULT) / 1e6; gl.deleteQuery(q);
    }
  }

  function present(...frame) {
    if (gl.isContextLost()) return;
    startClock(); draw(...frame); stopClock();
  }

  function draw(commands, count, vertices, bytes, batches, batchCount, changed) {
    if (!changed && !dirty) return;
    dirty = false;
    const drew = scene(commands >> 2, count);
    gl.bindVertexArray(null);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, W, H);
    gl.disable(gl.DEPTH_TEST); gl.disable(gl.BLEND);
    if (drew) {
      const detail = screenTarget.w < W * .93 && screenTarget.w >= W * .55;
      const p = detail ? (P.detailBlit ||= program('detailBlit')) : (P.blit ||= program('blit'));
      gl.useProgram(p.p); gl.uniform1i(p.u.uT, 0);
      if (detail) gl.uniform2f(p.u.uTexel, 1 / screenTarget.w, 1 / screenTarget.h);
      gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, screenTarget.tex); gl.drawArrays(gl.TRIANGLES, 0, 3);
    }
    else { gl.clearColor(0, 0, 0, 1); gl.clear(gl.COLOR_BUFFER_BIT); }
    if (!batchCount) return;
    const p = P.ui ||= program('ui'), I = heap.i32();
    gl.useProgram(p.p); gl.uniform2f(p.u.uR, 2 / W, 2 / H); gl.uniform1iv(p.u.uT, uiSamplers);
    uiTextures.fill(-2147483648);
    gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.bindVertexArray(ui.vao); gl.bindBuffer(gl.ARRAY_BUFFER, ui.vb); gl.bufferData(gl.ARRAY_BUFFER, heap.u8().subarray(vertices, vertices + bytes), gl.STREAM_DRAW);
    const quads = bytes / 96;
    if (quads > ui.quads) {
      ui.quads = Math.max(4096, quads * 2);
      const ix = new Uint32Array(ui.quads * 6);
      for (let i = 0, k = 0, v = 0; i < ui.quads; i++, v += 4) { ix[k++] = v; ix[k++] = v + 1; ix[k++] = v + 2; ix[k++] = v; ix[k++] = v + 2; ix[k++] = v + 3; }
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, ix, gl.STATIC_DRAW);
    }
    for (let b = 0, k = batches >> 2; b < batchCount; b++, k += 14) {
      if (I[k + 4] >= 0) { gl.enable(gl.SCISSOR_TEST); gl.scissor(I[k + 2], I[k + 3], I[k + 4], I[k + 5]); } else gl.disable(gl.SCISSOR_TEST);
      for (let i = 0; i < 8; i++) {
        const texture = I[k + 6 + i];
        if (uiTextures[i] !== texture) { bind(i, texture); uiTextures[i] = texture; }
      }
      gl.drawElements(gl.TRIANGLES, I[k + 1] / 4 * 6, gl.UNSIGNED_INT, I[k] / 4 * 24);
    }
    gl.disable(gl.SCISSOR_TEST); gl.bindVertexArray(null);
  }

  function start(canvas) {
    gl = canvas.getContext('webgl2', { alpha: false, antialias: false, depth: false, stencil: false, powerPreference: 'high-performance' });
    if (!gl) return false;
    aniso = gl.getExtension('EXT_texture_filter_anisotropic');
    if (aniso) anisoLimit = gl.getParameter(aniso.MAX_TEXTURE_MAX_ANISOTROPY_EXT);
    white = texture(0, 0); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([255, 255, 255, 255]));
    atlas = texture(1, 1); gl.texStorage2D(gl.TEXTURE_2D, 1, gl.R8, ATLAS, ATLAS);
    const strip = attributes => { const o = { vao: gl.createVertexArray(), vb: gl.createBuffer(), quads: 0 }; gl.bindVertexArray(o.vao); gl.bindBuffer(gl.ARRAY_BUFFER, o.vb); attributes(); return o; };
    trail = strip(() => { gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 12, 0); });
    ui = strip(() => {
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
      for (let i = 0; i < 4; i++) gl.enableVertexAttribArray(i);
      gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 24, 0); gl.vertexAttribPointer(1, 2, gl.FLOAT, false, 24, 8); gl.vertexAttribPointer(2, 4, gl.UNSIGNED_BYTE, true, 24, 16); gl.vertexAttribIPointer(3, 1, gl.INT, 24, 20);
    });
    gl.bindVertexArray(null);
    return true;
  }

  return {
    start, advance, glyph, present, gpuTime() { clock.asked = 3; return clock.ms; },
    get full() { return full; }, resetGlyphs,
    heap(h) { heap = h; }, size(w, h) { W = w; H = h; dirty = true; }, quality(q) { const s = Math.floor(q / 100) / 100, n = q % 100; if (s !== scale || n !== samples) { scale = s; samples = n; dirty = true; } },
    gpu() { const e = gl.getExtension('WEBGL_debug_renderer_info'); return String(e ? gl.getParameter(e.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER)); },
    meshUpload(id, skinned, vp, vb, ip, ib, wide) {
      let m = meshes.get(id);
      const U = heap.u8();
      if (!m) {
        m = { vao: gl.createVertexArray(), vb: gl.createBuffer(), ib: gl.createBuffer() };
        meshes.set(id, m); gl.bindVertexArray(m.vao); gl.bindBuffer(gl.ARRAY_BUFFER, m.vb); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, m.ib);
        const s = skinned ? 56 : 28, a = (i, n, t, norm, o) => { gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, n, t, norm, s, o); };
        a(0, 3, gl.FLOAT, false, 0); a(1, 4, gl.BYTE, true, 12); a(2, 4, gl.UNSIGNED_BYTE, true, 16); a(3, 2, gl.FLOAT, false, 20);
        if (skinned) { a(4, 3, gl.FLOAT, false, 28); a(5, 4, gl.BYTE, false, 40); a(6, 4, gl.UNSIGNED_BYTE, true, 44); a(7, 2, gl.UNSIGNED_BYTE, false, 48); a(8, 1, gl.UNSIGNED_BYTE, true, 50); a(9, 2, gl.UNSIGNED_SHORT, true, 52); }
      } else { gl.bindVertexArray(m.vao); gl.bindBuffer(gl.ARRAY_BUFFER, m.vb); }
      gl.bufferData(gl.ARRAY_BUFFER, U.subarray(vp, vp + vb), m.type ? gl.DYNAMIC_DRAW : gl.STATIC_DRAW);
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, U.subarray(ip, ip + ib), gl.STATIC_DRAW);
      m.type = wide ? gl.UNSIGNED_INT : gl.UNSIGNED_SHORT; m.size = wide ? 4 : 2;
      gl.bindVertexArray(null);
    },
    meshFree(id) { const m = meshes.get(id); if (m) { gl.deleteVertexArray(m.vao); gl.deleteBuffer(m.vb); gl.deleteBuffer(m.ib); meshes.delete(id); } },
    textureUpload(id, p, w, h, ch, filter, clamp, detail) {
      let t = textures.get(id);
      if (!t) textures.set(id, t = { t: gl.createTexture() });
      gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t.t); gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
      gl.texImage2D(gl.TEXTURE_2D, 0, ch === 1 ? gl.R8 : gl.RGBA8, w, h, 0, ch === 1 ? gl.RED : gl.RGBA, gl.UNSIGNED_BYTE, heap.u8().subarray(p, p + w * h * ch));
      if (filter === 2) gl.generateMipmap(gl.TEXTURE_2D);
      params(filter, clamp, detail); boundTex = null; dirty = true;
    },
    textureImage(id, bitmap, filter, clamp) {
      const t = { t: gl.createTexture() };
      textures.set(id, t); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t.t);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, bitmap); gl.generateMipmap(gl.TEXTURE_2D); params(filter, clamp); boundTex = null; dirty = true;
    },
    textureFree(id) { const t = textures.get(id); if (t) { gl.deleteTexture(t.t); textures.delete(id); } if (targets.has(id)) { freeTarget(targets.get(id)); targets.delete(id); } },
    targetCreate(id, w, h, n, mips) { targets.set(id, target(w, h, n, mips)); },
    targetSeal(id) { const t = targets.get(id); if (t) seal(t); }
  };
})();
