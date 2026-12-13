"""Domain.cs ve gerçek SQLite FK yapısına uygun çevrimdışı ER görseli."""
from pathlib import Path
from html import escape
from playwright.sync_api import sync_playwright
ROOT=Path(__file__).resolve().parents[1]
nodes=[
('AppUser / AspNetUsers',40,100,['PK Id : string','Email, FullName','Identity: parola hash ve roller']),
('Pet / Pets',490,100,['PK Id : int','FK OwnerId → AppUser','Name, Species, Breed','BirthDate, Weight']),
('Vaccine / Vaccines',940,100,['PK Id : int','FK PetId → Pet','Name, GivenDate, NextDose?']),
('Veterinarian',40,440,['PK Id : int','FK UserId → AppUser (unique)','Name, Specialty']),
('Appointment',490,440,['PK Id : int','FK PetId, VeterinarianId, ServiceId','StartsAt, EndsAt, Status','DurationMinutes, Price (snapshot)','Notes']),
('Service',940,440,['PK Id : int','Name, Description','DurationMinutes, Price']),
('VetHour',40,800,['PK Id : int','FK VeterinarianId','Day, OpenMinute, CloseMinute']),
('VetService',490,800,['PK/FK VeterinarianId','PK/FK ServiceId','Çoktan çoğa bağlantı tablosu']),
('Clinic',940,800,['PK Id : int','Name, Address, Phone','Tek klinik; ayrı FK bulunmaz']),
('ClinicHour',940,1100,['PK Id : int','Day (unique), OpenMinute','CloseMinute','Tek klinik ayarı; ClinicId yok'])]
s=['<svg xmlns="http://www.w3.org/2000/svg" width="1360" height="1450" viewBox="0 0 1360 1450"><defs><pattern id="grid" width="40" height="40" patternUnits="userSpaceOnUse"><path d="M40 0H0V40" fill="none" stroke="#1e293b" stroke-width="0.5"/></pattern><marker id="arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0 0L8 4L0 8" fill="none" stroke="#a78bfa"/></marker></defs><rect width="1360" height="1450" fill="#020617"/><rect width="1360" height="1450" fill="url(#grid)"/><g font-family="Consolas, monospace"><text x="40" y="45" fill="#e2e8f0" font-size="26">PatiTakip | ER diyagramı</text><text x="40" y="74" fill="#94a3b8" font-size="15">PK: birincil anahtar · FK: yabancı anahtar · Ok: ebeveynden bağımlı kayda</text>']
def line(d,label,x,y):
 s.append(f'<path d="{d}" fill="none" stroke="#a78bfa" stroke-width="2" marker-end="url(#arrow)"/><text x="{x}" y="{y}" fill="#c4b5fd" font-size="16">{escape(label)}</text>')
line('M410 160H490','1 : N',430,148)
line('M860 160H940','1 : N',875,148)
line('M220 290V440','1 : 0..1',235,372)
line('M675 310V440','1 : N',690,380)
line('M410 510H490','1 : N',430,497)
line('M940 510H860','1 : N',875,497)
line('M200 630V800','1 : N',215,730)
line('M330 630V740H580V800','1 : N',420,725)
line('M1120 630V740H770V800','1 : N',875,725)
for title,x,y,fields in nodes:
 h=72+len(fields)*27
 s.append(f'<rect x="{x}" y="{y}" width="370" height="{h}" rx="9" fill="#0f172a"/><rect x="{x}" y="{y}" width="370" height="{h}" rx="9" fill="#4c1d95" fill-opacity="0.24" stroke="#a78bfa" stroke-width="1.5"/><text x="{x+18}" y="{y+34}" fill="#f1f5f9" font-size="21">{escape(title)}</text><line x1="{x}" y1="{y+50}" x2="{x+370}" y2="{y+50}" stroke="#475569"/>')
 for i,f in enumerate(fields):s.append(f'<text x="{x+18}" y="{y+80+i*27}" fill="#cbd5e1" font-size="15">{escape(f)}</text>')
s.append('<text x="40" y="1370" fill="#94a3b8" font-size="16">Identity: AppUser — AspNetUserRoles — AspNetRoles (N:N).</text><text x="40" y="1400" fill="#94a3b8" font-size="15">Claims, tokens ve login yardımcı tabloları okunabilirlik için çizilmemiştir.</text></g></svg>')
svg=''.join(s)
(ROOT/'docs'/'er-diyagrami.svg').write_text(svg,encoding='utf-8')
with sync_playwright() as p:
 b=p.chromium.launch(executable_path='C:/Program Files/Google/Chrome/Application/chrome.exe',headless=True)
 page=b.new_page(viewport={'width':1360,'height':1450},device_scale_factor=1)
 page.set_content('<html><body style="margin:0">'+svg+'</body></html>')
 page.screenshot(path=str(ROOT/'docs'/'er-diyagrami.png'),full_page=True)
 b.close()
print('ER SVG ve PNG oluşturuldu.')
