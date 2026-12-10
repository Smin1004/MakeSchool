const FP={"B01_Heunghak":[[11.6,66.0],[8.7,59.0],[5.6,51.7],[48.2,47.8],[49.5,62.5],[44.7,62.9]],"B02_Hocheon":[[31.9,122.6],[24.6,105.0],[18.5,90.4],[29.9,86.1],[28.3,77.5],[43.0,77.9],[43.1,73.8],[51.2,74.2],[51.7,78.1],[47.8,78.6],[51.0,112.6],[44.3,112.6],[43.7,121.5]],"B03_Sejong":[[67.3,51.9],[66.8,46.6],[60.2,47.3],[58.7,31.1],[57.4,17.6],[60.7,17.3],[60.2,12.4],[64.8,12.0],[64.5,8.5],[68.9,8.1],[72.9,51.4]],"B04_Seoil":[[0.1,-37.7],[-1.5,-48.4],[4.2,-49.2],[0.7,-72.5],[4.2,-73.0],[3.5,-77.4],[19.8,-79.8],[24.1,-51.0],[30.0,-51.9],[31.5,-42.4]],"B05_Jideok":[[-30.5,-24.3],[-42.3,-62.6],[-34.5,-75.5],[-17.9,-91.2],[-8.1,-80.9],[-11.9,-77.3],[-7.0,-72.2],[-13.2,-66.5],[-18.8,-72.5],[-23.6,-68.0],[-16.4,-44.6],[-10.7,-46.4],[-6.1,-31.7]],"B06_Nuri":[[-82.1,-57.1],[-75.0,-60.1],[-71.5,-51.9],[-59.5,-57.0],[-51.6,-38.6],[-70.7,-30.5]],"B07_Library":[[-4.2,-85.4],[-15.7,-96.5],[-11.5,-100.8],[-9.7,-99.9],[-6.3,-103.6],[-4.8,-102.3],[4.1,-112.3],[9.2,-107.8],[11.0,-109.8],[15.8,-105.4],[17.3,-99.0],[4.2,-87.4],[5.5,-86.0],[5.8,-84.7],[4.9,-81.5],[3.5,-80.2],[1.2,-79.4],[-0.7,-79.1],[-2.0,-79.3],[-3.1,-80.1],[-4.0,-80.8],[-4.9,-82.2],[-4.9,-84.7]],"B08_Baeyang":[[-60.8,-79.1],[-75.8,-112.8],[-68.3,-116.1],[-67.6,-114.5],[-54.6,-120.3],[-55.6,-122.4],[-51.2,-124.4],[-50.0,-121.6],[-44.5,-124.0],[-45.8,-126.9],[-39.9,-129.5],[-39.2,-127.8],[-31.8,-131.0],[-30.7,-128.5],[-25.8,-127.1],[-23.8,-130.0],[-20.8,-130.5],[-19.0,-129.3],[-17.9,-127.5],[-18.1,-125.9],[-13.1,-125.5],[-11.4,-127.2],[1.0,-115.4],[-10.6,-103.3],[-23.3,-115.3],[-31.6,-111.6],[-30.3,-108.8],[-46.4,-101.7],[-47.3,-103.8],[-51.1,-102.1],[-44.1,-86.5]],"B09_Club":[[-17.0,21.6],[-30.3,-8.9],[-18.2,-14.2],[-11.2,1.8],[-9.5,1.1],[-3.2,15.7]],"U01_Way1079180604":[[-49.5,-42.3],[-61.7,-69.8],[-51.9,-74.1],[-37.2,-40.6],[-40.5,-39.2],[-43.1,-45.1]],"X_Kinder":[[-25,45],[10,45],[10,80],[-25,80]]};
const L2LL=(x,z)=>[37.5866911+z/110988.6703,127.0976238+x/88323.1143];
const toC=(x,z)=>{const [la,lo]=L2LL(x,z);return C.Cartographic.fromDegrees(lo,la);};
const inside=(x,z,r)=>{let c=false;for(let i=0,j=r.length-1;i<r.length;j=i++){const [x1,z1]=r[i],[x2,z2]=r[j]; if((z1>z)!=(z2>z) && x<(x2-x1)*(z-z1)/(z2-z1)+x1) c=!c;} return c;};
const sd=(px,pz,a,b)=>{const dx=b[0]-a[0],dz=b[1]-a[1],L=dx*dx+dz*dz; let t=L?((px-a[0])*dx+(pz-a[1])*dz)/L:0; t=Math.max(0,Math.min(1,t)); return Math.hypot(px-a[0]-t*dx,pz-a[1]-t*dz);};
const dist=(x,z,r)=>{let m=1e9;for(let i=0;i<r.length;i++)m=Math.min(m,sd(x,z,r[i],r[(i+1)%r.length]));return m;};
const pct=(a,q)=>{if(!a.length)return null;const s=[...a].sort((x,y)=>x-y);return Math.round(s[Math.min(s.length-1,Math.round(q*(s.length-1)))]*10)/10;};
const VAL=[[1.645,80.485],[40,100],[30,90],[24.13,8.61],[1.79,-96.34]];
const val0=(await v.scene.sampleHeightMostDetailed(VAL.map(p=>toC(...p)))).map(p=>p&&Math.round(p.height*10)/10);
const RES={};
for(const [code,r] of Object.entries(FP)){
  const xs=r.map(p=>p[0]),zs=r.map(p=>p[1]); const st=1.5, x0=Math.min(...xs)-9,x1=Math.max(...xs)+9,z0=Math.min(...zs)-9,z1=Math.max(...zs)+9;
  const cells=[]; for(let z=z0;z<=z1+1e-6;z+=st) for(let x=x0;x<=x1+1e-6;x+=st) cells.push([x,z]);
  const carto=cells.map(([x,z])=>toC(x,z));
  const dtm=await C.sampleTerrain(v.terrainProvider,15,carto.map(c=>c.clone()));
  const dsm=[]; for(let i=0;i<carto.length;i+=500){const q=await v.scene.sampleHeightMostDetailed(carto.slice(i,i+500).map(c=>c.clone())); q.forEach(p=>dsm.push(p&&p.height!==undefined?p.height:null));}
  const inn=[],ring=[],mask=[]; let nIn=0,nBld=0;
  cells.forEach(([x,z],k)=>{const h=dsm[k],g=dtm[k].height; const nd=h===null?null:h-g; mask.push(nd!==null&&nd>=3?1:0);
    if(inside(x,z,r)){nIn++; if(h!==null){inn.push(h); if(nd>=3)nBld++;}} else {const d=dist(x,z,r); if(d>=3&&d<=8&&h!==null&&nd<1.5) ring.push(h);} });
  let rle=[],prev=mask[0],n=0; for(const m of mask){if(m===prev)n++;else{rle.push(n);prev=m;n=1;}} rle.push(n);
  const nx=Math.round((x1-x0)/st)+1;
  RES[code]={roof_p10:pct(inn,.1),roof_p50:pct(inn,.5),roof_p90:pct(inn,.9),roof_p98:pct(inn,.98),roof_max:pct(inn,1),ground_min:pct(ring,0),ground_p10:pct(ring,.1),ground_p50:pct(ring,.5),ground_p90:pct(ring,.9),ground_max:pct(ring,1),n_in:nIn,bld_cover:Math.round(nBld/Math.max(1,nIn)*100)/100,grid:{x0,z0,st,nx,first:mask[0]},rle:rle.join('.')};
}
const val1=(await v.scene.sampleHeightMostDetailed(VAL.map(p=>toC(...p)))).map(p=>p&&Math.round(p.height*10)/10);
return {val0,val1,tilesets:ts,RES};
