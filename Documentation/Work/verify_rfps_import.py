from pathlib import Path
src=Path(r'D:\Unity Projects\Fps_Shooting_Commando\Assets\RFPSP');dst=Path('Assets/RFPS/Package');files=[p for p in src.rglob('*') if p.is_file()];missing=[str(p.relative_to(src)) for p in files if not (dst/p.relative_to(src)).is_file()]
Path('Documentation/RFPS-ImportCompleteness.txt').write_text(f'Source files (including metadata): {len(files)}\nImported source files present: {len(files)-len(missing)}\nMissing: {missing}\n',encoding='utf-8');print(len(files), 'source files;',len(missing),'missing')
