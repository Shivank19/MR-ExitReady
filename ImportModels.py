import glob,tarfile,os,re,pathlib
for f in glob.glob(os.environ['APPDATA']+'/Unity/Asset Store-5.x/*/*/*.unitypackage'):
 if not f.endswith(('Fire Extinguisher Realistic.unitypackage','Survivalist character.unitypackage')):continue
 t=tarfile.open(f)
 d={m.name.split('/')[0]:t.extractfile(m).read().decode().splitlines()[0] for m in t if m.name.endswith('pathname')}
 def read(k,s='asset'):return t.extractfile(k+'/'+s).read()
 root=pathlib.Path(__file__).resolve().parent/'Assets/ExitReady/Licensed'
 todo=[k for k,p in d.items() if p.endswith(('/Survivalist (1).prefab','Stand--Idle.anim.fbx','Locomotion--Walk_N.anim.fbx','Fire Extinguisher.fbx','Fire Extinguisher Albedo.png'))]
 seen=set()
 while todo:
  k=todo.pop()
  if k in seen:continue
  seen.add(k)
  p=d[k].split('/')[-1]
  assert re.fullmatch(r'[a-zA-Z0-9_. ()-]+',p)
  out=root/('Resources/Models' if p.endswith(('.prefab','.anim.fbx','Fire Extinguisher.fbx','Albedo.png')) else 'Dependencies')/p
  out.parent.mkdir(parents=True,exist_ok=True)
  meta=read(k,'asset.meta')
  data=read(k)
  if p.endswith('.mat'):
   data=re.sub(rb'm_Shader: .*',b'm_Shader: {fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}',data)
   data=data.replace(b'_MainTex:',b'_BaseMap:').replace(b'_Color:',b'_BaseColor:')
   data=re.sub(rb'(- _(?:BumpMap|MetallicGlossMap|OcclusionMap|ParallaxMap|DetailMask|EmissionMap):\s+m_Texture: )[^\n]+',rb'\g<1>{fileID: 0}',data)
  if p.endswith('.png'):meta=re.sub(rb'maxTextureSize: [0-9]+',b'maxTextureSize: 1024',meta)
  refs=meta+(data if p.endswith(('.mat','.prefab')) else b'')
  todo.extend(i.decode() for i in re.findall(rb'guid: ([a-f0-9]{32})',refs) if i.decode() in d)
  out.write_bytes(data)
  pathlib.Path(str(out)+'.meta').write_bytes(meta)
  print(p)

