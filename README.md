# KolayExpert – SolidWorks Toplu Makro Eklentisi

TekyazExpert tarzında, SolidWorks'ün içinde kendi **"KolayExpert"** ribbon sekmesiyle çalışan C# eklentisi (add-in).
Parça, montaj ve çizim dokümanlarında aynı sekme görünür; komutlar ayrıca **Araçlar** menüsünde ve araç çubuklarında da yer alır.

![KolayExpert ribbon](docs/ribbon.png)

## Komutlar (34 adet)

### Sac Metal
| Komut | Ne yapar |
|---|---|
| **Açınım DXF** | Aktif sac parçanın (montajda seçili parçanın) açınımını DXF kaydeder. Kalınlık / malzeme / açınım ölçüsünü gösterir. |
| **Toplu DXF** | Montajdaki tüm sac parçaların (alt montajlar dahil, konfigürasyon bazında) açınımlarını adetleriyle DXF kaydeder. İstenirse `2mm_DKP` gibi kalınlık klasörlerine ayırır. |
| **Sac Raporu** | CSV (Excel): parça, konfigürasyon, tanım, adet, malzeme, kalınlık, açınım boy/en, birim/toplam alan, büküm sayısı, dış/iç kesim boyu, birim/toplam ağırlık + malzeme-kalınlık özeti. |
| **DXF Adı** | Açınım dosya adında görünecek alanları (dosya adı, konfigürasyon, kalınlık, malzeme, adet, tanım) ve **istediğiniz özel özellikleri** işaretleyip sıralarsınız; ayırıcı karakter ve canlı önizleme. |
| **Kalınlık Özeti** | Malzeme + kalınlık bazında toplam adet, m², kesim metresi, büküm ve kg (sac siparişi için) ekranda. |
| **Sac Özellik Yaz** | Açılan tabloda hangi özelliklerin yazılacağını seçersiniz; kendi özelliklerinizi (sabit metin veya `{KALINLIK}`, `{BOY}`, `{EN}`, `{BUKUM}`, `{MALZEME}`, `{AGIRLIK}`, `{ALAN}`, `{KESIM}`, `{ADET}`, `{DOSYA}`, `{KONF}`, `{TARIH}` etiketleriyle) ekleyebilirsiniz. Liste hatırlanır. Montajda parça seçiliyse yalnızca ona yazar. |

### Dışa Aktar
| Komut | Ne yapar |
|---|---|
| **PDF** | Aktif çizimi tüm sayfalarıyla PDF yapar. Parça/montajdayken aynı adlı .SLDDRW'yi bulup onu çıkarır. |
| **DWG** | Aynı mantıkla DWG (çok sayfalıysa her sayfa ayrı dosya). |
| **STEP** | Aktif parça/montaj → STEP (AP203/214 ayardan). |
| **Toplu Çizim** | Seçilen klasördeki (isteğe göre alt klasörler dahil) tüm çizimleri PDF / DWG / DXF yapar. |
| **Toplu STEP** | Montajdaki tüm parçaları (isteğe göre alt montajları) ya da bir klasördeki modelleri STEP yapar. |
| **Montajı Topla** | Pack and Go: montaj + parçalar (+ istenirse çizimler) tek klasöre. |

### Özellikler
| Komut | Ne yapar |
|---|---|
| **Özellik Editörü** | Dosya geneli veya konfigürasyona özel özellikleri tablo halinde ekle/düzenle/sil. "Standart Satırları Ekle" butonu. |
| **Toplu Özellik** | Montajdaki tüm parçalara aynı özelliği yazar. `{DOSYA}`, `{DOSYAUZANTI}`, `{KONF}` etiketleri; sadece boş olanlara yazma seçeneği. |
| **Standart Özellikler** | Tanım, Parça No, Malzeme (`SW-Material@`), Ağırlık (`SW-Mass@`), Çizen, Revizyon... eksik olanları ekler (mevcutlara dokunmaz). |
| **Stok Ölçüsü** *(v2.5)* | Her parçanın sınır kutusunu (parça eksenlerine göre) hesaplar, büyükten küçüğe sıralar, ek pay ekleyip yukarı yuvarlar ve *Stok Boy / Stok En / Stok Yükseklik / Stok Ölçüsü* özelliklerine yazar (adlar değiştirilebilir). Birden çok konfigürasyonu olan parçada konfigürasyona özel yazar. Sonuç tablosu Excel'e aktarılabilir. |
| **Eksik Özellik** *(v2.5)* | Zorunlu özellikleri (varsayılan Tanım; Parça No; Malzeme) boş olan parçaları listeler; Excel'e aktarma, çift tıklayınca parçayı açma. |

### Montaj
| Komut | Ne yapar |
|---|---|
| **Malzeme Listesi** | **Resimli Excel** (.xlsx) veya CSV. Sütunları siz seçer ve sıralarsınız: No, Resim, Dosya Adı, Konfigürasyon, Tip, Adet, Tanım, Malzeme, Sac Kalınlık, Açınım, Ağırlıklar, Yol + parçalardaki **tüm özel özellikler**. Seçim hatırlanır. |
| **Renk Kataloğu** | RAL kataloğu + kendi renkleriniz. 'Boyama modu' açıkken tıkladığınız parça (veya yüz) seçili renge boyanır; bileşen / parça dosyası / yüz seçeneği, renk adını 'Renk' özelliğine yazma. |
| **Renklendir / Renkleri Sil** | Her farklı parçaya rastgele renk (aynı parçalar aynı renk) / bileşen renklerini kaldırır. |
| **Tümünü Göster** | Gizli bileşenleri gösterir; istenirse bastırılmışları geri yükler. |
| **Kütle Raporu** | Kütle, hacim, yüzey alanı, yoğunluk, ağırlık merkezi (+ sac ise kalınlık ve açınım). |
| **Çizimi Aç** | Aktif / seçili parçanın aynı adlı çizimini açar. |
| **Maliyet** | Profesyonel arayüzlü montaj maliyet hesabı (başlık şeridi, ikonlu araç çubuğu, özet kartları, renkli imalat tipi etiketleri) (işçilik hariç, elle eklenir). Parçaları TORNA / FREZE / SAC / KAYNAK / SATINALMA / DÖKÜM olarak sınıflar; stok ölçüsünü çıkarır, torna takım yolunu simüle eder (kaba/ince paso, delme, kesme), freze, lazer/abkant, kaynak teli/gazı hesaplar. Elektrik = kc × talaş hacmi / verim + bekleme gücü × süre; birim fiyat internetten (veya faturadan), döviz TCMB'den. Tablo, CSV ve HTML rapor; tabloda bir satıra sağ tıklayınca parça SolidWorks'te (montajdaki konfigürasyonuyla) açılır veya dosya konumu gösterilir. Sütun başlığına tıklayınca Excel benzeri sıralama ve değer filtresi; görünen veya seçili satırlara toplu imalat tipi atama. Fiyatı olmayan satın alma kalemleri için onay sorup internetten tahmini adet fiyatı çeker (paket fiyatı adete bölünür, KDV düşülür, düzenlenebilir). Her satırda sıra numarası (sıralama/filtreden sonra 1..n) ve parça resmi (SolidWorks önizlemesi, yoksa Windows küçük resmi; diskte önbelleklenir, üzerine gelince büyük önizleme, detayda büyük resim, HTML raporda da resimli). Büyük montajlar için: tüm özel özellikler (Property Tab Builder alanları) sütun olarak gelir, 'Sütunlar' ile seçilir; 'Kurallar' ile satın alınanlar özellik değerinden (ör. Tedarik = Satın Alma) veya stok kodundan (S+3 harf+4 rakam) otomatik tespit edilir ve geometrileri okunmaz; hızlı arama (Ctrl+F), analizi Esc ile durdurma, kartlara tıklayınca filtre, Üst montaj sütunu. Dairesel mil/boru kesim boyu: Ø100 ve altı +3 mm, üstü +6 mm (`[KesimBoyu]`). **Çok operasyonlu parçalar (v2.2):** her parçanın sıralı bir operasyon rotası vardır (ör. Testere › CNC Torna › CNC Freze › Isıl işlem › Taşlama); her adımın süresi, ayar süresi, kWh ve fason bedeli ayrı hesaplanır. Rota geometriden otomatik çıkar (tornalanan parçada kama kanalı/düzlem/radyal delik varsa ayrı CNC Freze adımı, freze tezgahının güç ve bağlama değerleriyle), `ROTA` özelliğinden okunur ("Torna > Freze > Isıl İşlem > Taşlama") veya `Isıl İşlem`/`Taşlama`/`Boya` gibi özellikler doluysa ilgili adım eklenir; detaydaki *Operasyon rotası* panelinde adım eklenir/silinir/sıralanır, süre ve fason fiyatı elle yazılabilir, *Otomatiğe dön* ile sıfırlanır. *Operasyon* menüsünden görünen (filtrelenmiş) tüm satırlara işlem eklenip kaldırılır; *Tezgah yükü* her tezgah için toplam saat/kWh/fason bedelini gösterir (HTML raporda da). **Süreler elle girilmez (v2.3):** rotaya sonradan eklenen her tezgah adımının süresi de modelden hesaplanır (matkap: modeldeki delikler, torna/freze/lazer/kaynak: ilgili simülasyon); model yetersizse ağırlığa göre kaba tahmin (`[SureTahmini]`). *Operasyon > Süre kalibrasyonu*: üretimden bilinen 5-10 parçanın gerçek süresini girin (tablodan seçerek, rota panelinden veya üretimin Excel/CSV listesinden: Parça veya stok kodu ; İşlem ; Dakika); her tezgah için katsayı = Σ gerçek / Σ hesap bulunur, `[Kalibrasyon]` bölümüne yazılır ve montajdaki tüm parçalara uygulanır (referanslar `kalibrasyon.csv`). Taşlama `[Taslama]`, fason işlemler (ısıl işlem kg, boya m², galvaniz kg...) `[FasonIslemler]`, özellik kuralları `[Rota]`. Ayarlar `bin\Release\MaliyetAyarlar\` (ilk çalıştırmada oluşur). Parça özellikleri: `IMALAT`, `FIYAT`, `PARA_BIRIMI`, `KAYNAK_BOYU_MM`, `ROTA`. |
| **Nerede Kullanılıyor** *(v2.5)* | Açık parçayı (veya montajda seçili bileşeni) seçilen klasördeki (isteğe göre alt klasörler) montaj ve teknik resimlerde arar; dosyalar açılmadan referansları okunur. Doğrudan kullananlar ve üst seviyeler (*2. seviye, 3. seviye...* ve hangi montaj üzerinden) listelenir; yalnız dosya adıyla eşleşenler sarı gösterilir. |

### Kesim *(v2.5)*
| Komut | Ne yapar |
|---|---|
| **Profil Kesim** | Kaynaklı yapı kesim listelerinden profil (tanım + malzeme), boy ve adeti alır (liste elle de girilir/düzenlenir). Her profil ayrı optimize edilir: birden çok stok boyu (örn. 6000;12000), testere payı, baş/son kesim ve kullanılabilir artık sınırı. Her çubuğa en iyi oturan parça birleşimi aranır, sonra boş kalan çubuklar diğerlerine dağıtılarak çubuk sayısı azaltılır. Görsel kesim planı (fire kırmızı, kullanılabilir artık yeşil taralı) ve sipariş özetli Excel. |
| **Sac Yerleşim** | Sac parçaların açınım ölçülerini (kesim listesindeki sınırlayıcı kutu) malzeme + kalınlık gruplarıyla alır, levhalara MaxRects yöntemiyle dikdörtgen olarak yerleştirir. Levha ölçüsü, parça arası boşluk, kenar payı, döndürme. Levha levha görsel yerleşim, doluluk yüzdesi, Excel (parça koordinatları) ve PNG çıktısı. |

### Teknik Resim
| Komut | Ne yapar |
|---|---|
| **QR Ekle** | Aktif çizime QR kod ekler. İçerik: `{DOSYA}`, `{YOL}`, `{KONF}`, `{TARIH}`, `{SAYFA}` ve `{P:Özellik}` (çizimdeki modelin özel özellikleri). Köşe, boyut, kenar boşluğu, tüm sayfalar; canlı QR önizleme. |
| **Toplu QR** | Klasördeki tüm çizimlere QR ekleyip kaydeder. |

### Araçlar
**Toplu Kaydet** (klasördeki tüm dosyaları güncel sürümle yeniden kaydeder), **Klasörü Aç**, **Ayarlar**, **Hakkında**.

## Ayarlar
- **Ribbon düğme yazıları:** `Altinda` (varsayılan: büyük resimli ikon, adı altında), `Yaninda` (küçük ikon + ad), `Yok` (sadece ikon). Düğmenin altında kısa ad yazar; fareyle üzerine gelince ne yaptığı ve nasıl kullanıldığı görünür. Değişiklik SolidWorks yeniden başlatılınca uygulanır.
`Ayarlar` komutu ile (dosya: `%AppData%\KolayExpert\ayarlar.xml`):
- **Açınım konfigürasyonu:** MontajdaKullanilan / AktifKonfigurasyon / TumKonfigurasyonlar / HerSeferindeSor (tüm konfigürasyonlarda dosya adına otomatik `{KONF}` eklenir)
- **Rapor formatı:** Excel (resimli) veya CSV, resim boyutu
- **Çıktı modu:** dosyanın yanına / dosya klasöründe `DXF`, `PDF`, `DWG`, `STEP`, `RAPOR` alt klasörleri / sabit bir klasör
- **DXF dosya adı şablonu:** `{AD}`, `{KONF}`, `{KALINLIK}`, `{MALZEME}`, `{ADET}`, `{TANIM}` → varsayılan `{AD}_{KALINLIK}mm_{MALZEME}_{ADET}AD`
- **DXF seçenekleri:** büküm çizgileri, gizli kenarlar, eskizler, yüz birleştirme, kütüphane özellikleri, forming tool, sınırlayıcı kutu
- **Kesim ve Stok Ölçüsü (v2.5):** profil stok boyları, testere payı, uç kesimleri, kullanılabilir artık; sac levha ölçüsü, boşluklar, döndürme; stok ölçüsü payı, yuvarlama ve özellik adları (pencerelerde son girilen değerler de buraya kaydedilir)
- CSV ayırıcı (`;` Türkçe Excel için), BOM dışı bileşenleri atlama, özellik adları, STEP protokolü

## Kurulum

**Gerekenler:** Windows, SolidWorks 2016 veya üzeri (64-bit), [.NET SDK](https://dotnet.microsoft.com/download) (6 veya üzeri) **ya da** Visual Studio 2019/2022.

1. Klasörü örn. `C:\KolayExpert` altına çıkarın.
2. SolidWorks `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS` dışında kuruluysa `derle.bat` içindeki `SWDIR` satırını düzeltin.
3. `derle.bat` çalıştırın → `bin\Release\KolayExpert.dll` oluşur.
   (Visual Studio ile: `KolayExpert.csproj` açın, **Release / x64** derleyin.)
4. `bin\Release\kur.bat` dosyasına **sağ tık → Yönetici olarak çalıştır**.
5. SolidWorks'ü açın. **Araçlar → Eklentiler**'de *KolayExpert* işaretli olmalı; ribbon'da **KolayExpert** sekmesi görünür.
   Sekme görünmezse: ribbon'a sağ tık → Sekmeler → KolayExpert.

**Kaldırma:** `kaldir.bat` (yönetici).

**Menüler görünmüyorsa:** klasördeki `tani.bat`'ı çalıştırın; DLL, COM kaydı, SolidWorks eklenti kaydı ve günlük dosyasını kontrol edip `tani.txt` raporu açar.

**Güncelleme (GitHub):** Depoyu bir kez `git clone https://github.com/mehmetmilci008/KolayExpert` ile indirin. Sonraki her güncellemede SolidWorks kapalıyken `guncelle.bat` çalıştırın (son sürümü çeker ve derler). Kayıt yolu değişmediği için `kur.bat`'ı tekrar çalıştırmak gerekmez.

## Notlar / sınırlamalar
- Açınım ölçüleri, kesim boyları ve büküm sayısı **kesim listesi özelliklerinden** okunur (İngilizce ve Türkçe SolidWorks adları tanınır). Bulunamazsa açınım geçici açılıp gövde kutusundan **yaklaşık** hesaplanır (raporda "yaklaşık" notu düşülür).
- Açınım DXF/DWG varsayılan olarak **geçici bir çizim üzerinden** alınır: açınım görünüşü büküm çizgileri açık şekilde 1:1 yerleştirilir, yanına **üstten, sağdan ve izometrik** görünüşler eklenir, dosya kaydedilir ve geçici çizim kaydedilmeden kapatılır. Görünüşler, format (DXF/DWG), boşluk ve büküm notları Ayarlar'dan açılıp kapatılabilir.
- Bu yöntem herhangi bir nedenle başarısız olursa doğrudan parçadan aktarıma düşülür (parça penceresi açılır ve hemen kapatılır).
- Açınım DXF'inde büküm çizgileri ve büküm notları **yeşil** (renk 3) yazılır, kesim konturu beyaz kalır. Üstten/sağdan/izometrik görünüşlerde teğet kenarlar gizlenir; gizli çizgiler ve parçadan gelen eskiz/büküm çizgileri silinir (Ayarlar → *Büküm çizgileri ve notları yeşil*, *Ek görünüşleri temizle*). Renk/temizlik DXF çıktısında uygulanır; DWG çıktısında yalnız teğet kenar ayarı geçerlidir.
- Geçici çizim için SolidWorks'ün varsayılan çizim şablonu kullanılır (Seçenekler → Varsayılan Şablonlar); antet/sayfa formatı çıktıya eklenmez.
- Çok gövdeli (multibody) sac parçalarda DXF ilk açınımı alır; her gövde için ayrı DXF gerekiyorsa söyleyin, ekleyelim.
- Sac raporundaki alan = açınım boy × en (fire dahil değil).
- Toplu işlemler sırasında **İptal** butonu vardır; işlem bitince günlük penceresinde başarılı/hatalı dosyalar listelenir.
- Toplu Kaydet geri alınamaz – önce yedek alın.
- **Sac Yerleşim** gerçek şekil yerine açınımın sınır dikdörtgenini kullanır (iç boşluklar, girintiler değerlendirilmez); laser için DXF yerleşimi üretmez.
- **Stok Ölçüsü** parça koordinat eksenlerine hizalı kutudur; eğik modellenmiş parçalarda gerçek ölçüden büyük çıkabilir.
- **Profil Kesim** gönyeli kesimlerde boyu kesim listesindeki uzunluk değerinden alır.

## Kurulum dosyası (setup.exe)
`tools/kurulum/KolayExpert.nsi` (NSIS), `bin\Release` çıktısından tek dosyalık kurulum üretir. Hedef bilgisayarda .NET SDK veya git gerekmez; `Program Files\KolayExpert` altına kurar, SolidWorks'e kaydeder, güncellemede ve kaldırmada maliyet ayarlarını korur. Fiyatlar/ayarlar pakete konmaz.
```
makensis -DSURUM=2.5.1 -DKAYNAK=<bin\Release> -DCIKTI=KolayExpert_Setup_2.5.1.exe KolayExpert.nsi
```

## Proje yapısı
```
SwAddin.cs                 Eklenti giriş noktası, ribbon, komut geri çağırımları, COM kaydı
Core/Sw.cs                 SolidWorks API yardımcıları (açma/kapama, montaj gezinme, özellikler, birimler)
Core/SheetMetal.cs         Sac bilgisi okuma (kalınlık, kesim listesi, açınım kutusu) ve DXF dışa aktarım
Core/Settings.cs           Ayarlar (XML)
Core/CutOptimizer.cs       1B profil kesim optimizasyonu (v2.5)
Core/RectNester.cs         MaxRects dikdörtgen sac yerleşimi (v2.5)
Core/CutList.cs            Kesim listesi okuma, dosya referansları (v2.5)
Commands/*.cs              Komut grupları (Sac, Dışa Aktar, Özellik, Montaj, Kesim, Araçlar)
Maliyet/*.cs               Maliyet hesabı (geometri okuma, torna simülasyonu, maliyet motoru, form, rapor)
UI/*.cs                    Formlar (ilerleme, sonuç, özellik editörü, ayarlar)
Icons/                     Ribbon ikonları (20–128 px)
tools/make_icons.py        İkon üretici (Python + Pillow)
tools/derleme-kontrol/     SolidWorks olmadan söz dizimi kontrolü (Mono + API taslağı)
tools/kesim-test/          Kesim ve yerleşim algoritmalarının testleri (test.bat)
```
Yeni komut eklemek için: `SwAddin.cs` içindeki `Groups` tablosuna satır + aynı adlı `public void Cmd_...()` metodu, ve ilgili grubun ikon şeridine bir ikon.
