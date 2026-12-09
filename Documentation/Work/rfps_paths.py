from pathlib import Path
for p in Path('Assets/RFPS/Dependencies/Control-Freak-2').rglob('*.cs'):
 s=p.read_text(encoding='utf-8-sig');n=s.replace('Assets/Plugins/Control-Freak-2/','Assets/RFPS/Dependencies/Control-Freak-2/')
 if n!=s:p.write_text(n)
p=Path('Assets/_Can Em All/Scripts/CanEmAll/FactoryBatPlaytest.cs');s=p.read_text().replace('var look=p.GetComponentInChildren<RFPS.SmoothMouseLook>();','Behaviour look=p.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();if(!look)look=p.GetComponentInChildren<RFPS.SmoothMouseLook>();');p.write_text(s)
