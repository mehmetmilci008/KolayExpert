# KolayExpert – çalışma notları

SolidWorks için C# (.NET Framework 4.8) eklentisi. Kullanıcı ile iletişim Türkçe.

## Her revizyonda
1. Değişikliği yap.
2. `sh tools/derleme-kontrol/kontrol.sh` ile derleme kontrolü (Mono + `SwStubs.cs`). Yeni bir SolidWorks API üyesi kullanıldıysa
   `tools/derleme-kontrol/SwStubs.cs` taslağına da ekle (gerçek imzayla).
3. `Properties/AssemblyInfo.cs` içindeki sürümü artır, gerekiyorsa `README.md`'yi güncelle.
4. Türkçe, ne değiştiğini anlatan commit mesajıyla `main`'e gönder (kullanıcı revizyonların otomatik olarak GitHub'a gönderilmesini istedi).

## Notlar
- `tools/` klasörü csproj'da derlemeden hariç (`<Compile Remove="tools\**" />`). Bu satır silinirse SwStubs.cs gerçek interop türlerini gölgeler ve SolidWorks eklentiyi hiç yüklemez (v1.5–1.5.2 hatası).
- Gerçek SolidWorks interop DLL'leri depoda yok (lisanslı); derleme kullanıcının bilgisayarında `derle.bat` ile yapılır.
- İkonlar değiştiğinde `SwAddin.GroupIdBase` artırılmalı ve eski taban `OldGroupIds`'e eklenmeli (SolidWorks ikonları grup numarasına göre önbelleğe alır).
- Ribbon komutları `SwAddin.cs` → `Groups` tablosu; ikonlar `tools/make_icons.py` ile üretilir (grup şeridindeki ikon sırası komut sırasıyla aynı olmalı).
- Ayarlar `Core/Settings.cs` (XmlSerializer; listeleri yapıcıda başlatma, null bırak).
- Kesim/yerleşim algoritmaları (`Core/CutOptimizer.cs`, `Core/RectNester.cs`) değişince `tools/kesim-test/test.bat` ile testleri çalıştır.
