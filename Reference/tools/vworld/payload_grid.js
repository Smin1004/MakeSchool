const L2LL=(x,z)=>[37.5866911+z/110988.6703,127.0976238+x/88323.1143];
const toC=(x,z)=>{const [la,lo]=L2LL(x,z);return C.Cartographic.fromDegrees(lo,la);};
const G={x0:-95,x1:80,z0:-140,z1:130,st:1.5};
const cells=[]; for(let z=G.z0;z<=G.z1+1e-6;z+=G.st) for(let x=G.x0;x<=G.x1+1e-6;x+=G.st) cells.push([x,z]);
const carto=cells.map(([x,z])=>toC(x,z));
const VAL=[[1.645,80.485],[40,100],[30,90],[24.13,8.61],[1.79,-96.34]];
const val0=(await v.scene.sampleHeightMostDetailed(VAL.map(p=>toC(...p)))).map(p=>p&&Math.round(p.height*10)/10);
const dtm=await C.sampleTerrain(v.terrainProvider,15,carto.map(c=>c.clone()));
const dsm=[]; for(let i=0;i<carto.length;i+=500){const q=await v.scene.sampleHeightMostDetailed(carto.slice(i,i+500).map(c=>c.clone())); q.forEach(p=>dsm.push(p&&p.height!==undefined?Math.round(p.height*10):'n'));}
const val1=(await v.scene.sampleHeightMostDetailed(VAL.map(p=>toC(...p)))).map(p=>p&&Math.round(p.height*10)/10);
G.nx=Math.round((G.x1-G.x0)/G.st)+1; G.nz=Math.round((G.z1-G.z0)/G.st)+1;
return {val0,val1,G,dsm:dsm.join(','),dtm:dtm.map(p=>Math.round(p.height*10)).join(',')};
