// İlk çalıştırmada ayar dosyaları yoksa oluşturulur. Değerler ÖRNEKTİR: kendi tezgah ve fiyatlarınızla güncelleyin.
using System.IO;
using System.Text;

namespace KolayMaliyet
{
    public static class VarsayilanDosyalar
    {
        public static void Olustur(string klasor)
        {
            Yaz(Path.Combine(klasor, "ayarlar.ini"), INI);
            Yaz(Path.Combine(klasor, "malzemeler.csv"), MALZEME);
            Yaz(Path.Combine(klasor, "lazer_hizlari.csv"), LAZER);
            Yaz(Path.Combine(klasor, "satinalma_fiyatlari.csv"), SATINALMA);
        }

        private static void Yaz(string yol, string icerik)
        {
            if (File.Exists(yol)) return;
            File.WriteAllText(yol, icerik.Replace("\n", "\r\n"), new UTF8Encoding(true));
        }

        public const string INI =
@"; ===================================================================
;  KolayMaliyet ayarları  —  ; ile başlayan satırlar yorumdur
;  Ondalık ayırıcı olarak nokta veya virgül kullanabilirsiniz.
;  Tüm fiyatlar ÖRNEKTİR, kendi tedarikçi fiyatlarınızla değiştirin.
; ===================================================================

[Genel]
; Parçanın imalat tipini zorlamak için özel özellik adı.
; Değerler: TORNA, FREZE, SAC, KAYNAK, SATINALMA, DOKUM, HARIC
OzellikTip=IMALAT
; Satın alınan parçalarda birim fiyat ve para birimi özel özellikleri
OzellikFiyat=FIYAT
OzellikParaBirimi=PARA_BIRIMI
; Kaynaklı parça/montajda gerçek kaynak dikiş boyu (mm) — varsa tahmin yerine bu kullanılır
OzellikKaynakBoyu=KAYNAK_BOYU_MM
; Dosya yolunda bu kelimelerden biri geçerse parça SATINALMA kabul edilir (| ile ayırın)
SatinAlmaKlasorleri=toolbox|satin alma|satınalma|satinalma|standart parca|standart parça|vendor|tedarikci|tedarikçi|katalog
; Toolbox (cıvata, somun, pul) parçaları otomatik SATINALMA olsun mu (1/0)
ToolboxSatinAlma=1
; Torna sayılması için: parça hacmi / dönel zarf hacmi oranı alt sınırı
TornaDonelOranSiniri=0.80
; Montajdaki alt montajlar: içlerindeki parçalar da sayılır (1/0)
AltMontajlariAc=1

[Elektrik]
; TL/kWh — vergiler ve dağıtım bedeli dahil, sanayi tarifesi
BirimFiyat_TL_kWh=4.00
SonGuncelleme=örnek değer (güncellenmedi)
Kaynak=-
; Program açılışta internetten güncellemeyi dener (1/0)
OtomatikGuncelle=1
; Tarifeye eklenecek vergi/fon çarpanı (ör. %1 elektrik tüketim vergisi için 1.01). KDV indirilebildiği için dahil edilmez.
VergiCarpani=1.01
; İnternet kaynakları:  URL | regex | birim(krs veya tl)
; regex'te (?<fiyat>...) grubu zorunlu, (?<dagitim>...) grubu varsa toplanır.
; Sayfa düz metne çevrilip regex aranır. Site yapısı değişirse sadece bu satırı düzenleyin.
Kaynak1=https://www.epdk.gov.tr/Detay/Icerik/3-0-1-3/elektriktarifeler|Sanayi[^0-9]{0,120}?(?<fiyat>\d{2,3}[,.]\d{2,4})[^0-9]{1,40}(?<dagitim>\d{2,3}[,.]\d{2,4})|krs
Kaynak2=https://www.aydemperakende.com.tr/tarifeler|Sanayi[^0-9]{0,120}?(?<fiyat>\d{2,3}[,.]\d{2,4})[^0-9]{1,40}(?<dagitim>\d{2,3}[,.]\d{2,4})|krs
; Kaynak3=...

[Kur]
; TCMB'den otomatik alınır (döviz satış). Malzeme fiyatı USD/EUR girilebilir.
USD=0
EUR=0
SonGuncelleme=-
TCMB_URL=https://www.tcmb.gov.tr/kurlar/today.xml

; -------------------------------------------------------------------
;  TEZGAHLAR
;  Elektrik = (kesme enerjisi / verim) + bekleme gücü x toplam süre
;  Kesme enerjisi = kc (N/mm2) x kaldırılan talaş hacmi (mm3)  -> fiziksel olarak en doğru yöntem
;  BeklemeGucu: iş mili dönerken kesmeden bağımsız çekilen güç
;  (hidrolik ünite, soğutma sıvısı pompası, servo sürücüler, kontrol, fanlar, talaş konveyörü)
;  Kendi tezgahınızda bir pens ampermetre ile boşta ölçüp yazmanız en doğrusudur.
; -------------------------------------------------------------------

[CNC_Torna]
MilGucu_kW=11
BeklemeGucu_kW=3.0
Verim=0.80
MaxDevir_dk=3500
HizliHareket_m_dk=20
TakimDegistirme_sn=3
YanasmaMesafesi_mm=2
BaglamaSuresi_dk=3
MaxMatkapCapi_mm=32
KesmeKalemGenisligi_mm=3
KesmeIlerlemesi_mm_dev=0.08
; Stok çubuk: çapa eklenecek toplam pay (boy payı [KesimBoyu] bölümünde)
StokCapPayi_mm=3
; Stok testereyle kesim boyunda geliyorsa 0 (tornada kesme operasyonu yok), çubuktan tornada kesiliyorsa 1
TornadaKesme=0
IncePasoPayi_mm=0.3
; Çapta bu değerden küçük derinlikler (ör. pah, çok sığ basamak) kaba pasoya sokulmaz
MinKabaDerinlik_mm=0.2
StandartCaplar=6 8 10 12 14 16 18 20 22 25 28 30 32 35 38 40 42 45 50 55 60 65 70 75 80 85 90 100 110 120 130 140 150 160 170 180 200 220 250 280 300
FireOrani=0.03

[KesimBoyu]
; Dairesel mil ve borularda kesim boyu = parça boyu + pay
; Çap sınırın altında/eşitse küçük pay, üstündeyse büyük pay. Örnek: 900 mm, Ø50 -> 903 mm
CapSiniri_mm=100
KucukCapPayi_mm=3
BuyukCapPayi_mm=6

[CNC_Freze]
MilGucu_kW=15
BeklemeGucu_kW=3.5
Verim=0.80
HizliHareket_m_dk=24
TakimDegistirme_sn=6
BaglamaSuresi_dk=5
; Blok stok: her boyuta eklenecek toplam pay
StokPayi_mm=4
; Kalınlık standart levhaya denk geliyorsa üst/alt yüz işlenmez
StandartKalinliklar=1 1.5 2 2.5 3 4 5 6 8 10 12 15 16 18 20 22 25 30 35 40 45 50 55 60 65 70 80 90 100 110 120 130 150 160 180 200
; Bu çaptan küçük delikler matkapla, büyükleri frezeyle (kaba hacme dahil) açılır
MatkapSiniri_mm=30
; Delik başına yanaşma/çıkma ve gagalama kaybı (sn)
DelikEkSure_sn=4
FireOrani=0.05
; Tornadan sonra frezede kama kanalı/düzlem açılırken MRR oranı (dar kanalda tam MRR alınamaz)
TornaSonrasiMRROrani=0.6

[Taslama]
; Silindirik / düzlem taşlama tezgahı
Guc_kW=7.5
BeklemeGucu_kW=2
; Ortalama yük oranı (taşlarken çekilen güç / motor gücü)
YukOrani=0.6
BaglamaSuresi_dk=4
; Taşlama hızı (cm² yüzey / dk, 0.2-0.3 mm talaş payıyla)
Hiz_cm2_dk=12
; Dönel parçada dış silindirik yüzeyin taşlanan oranı (yatak/rulman yerleri)
YuzeyOrani=0.35
; Dönel olmayan parçada toplam yüzeyin taşlanan oranı
DuzYuzeyOrani=0.15

[Matkap]
; Rotaya eklenen 'Matkap' adımı: süre modeldeki deliklerden hesaplanır
Guc_kW=2.2
BeklemeGucu_kW=0.4
BaglamaSuresi_dk=2
MaxDevir_dk=2500
DelikEkSure_sn=20

[SureTahmini]
; Modelden hesaplanamayan adımlar için kaba tahmin: ISLEM=sabit dk;kg başına dk  (kalibrasyonla düzelir)
Liste=TESTERE=0.5;0.15|TORNA=4;2.5|FREZE=6;3|DELME=1;0.4|TASLAMA=3;1.5|LAZER=0.5;0.4|ABKANT=0.5;0.3|KAYNAK=3;1.5

[Kalibrasyon]
; Tezgah katsayısı = gerçek süre / hesaplanan süre. 'Operasyon > Süre kalibrasyonu' penceresi otomatik doldurur.
; Ör. TORNA=1.35 -> hesaplanan torna süreleri %35 uzatılır (tüm parçalarda). Elle girilen sürelere uygulanmaz.
TORNA=1
FREZE=1

[FasonIslemler]
; Dışarıda yaptırılan işlemler: KOD=birim;fiyat;görünen ad   (birim: kg, m2 veya adet; fiyat TL)
; Fiyatlar ÖRNEKTİR, kendi tedarikçi fiyatlarınızla değiştirin. Yeni işlem ekleyebilirsiniz (| ile ayırın).
Liste=ISIL=kg;40;Isıl işlem (ıslah/sertleştirme)|BOYA=m2;150;Boya|GALVANIZ=kg;30;Sıcak daldırma galvaniz|KAPLAMA=m2;250;Kaplama (krom/nikel)|FASON=adet;0;Diğer fason işlem

[Rota]
; Parçada bu özelliklerden biri doluysa rota oradan okunur. Örnek değer: Torna > Freze > Isıl İşlem > Taşlama
OzellikAdlari=ROTA|Rota|OPERASYONLAR|Operasyonlar|Operasyon|İŞ AKIŞI|İş Akışı
; Özellik kuralı: özellik doluysa (Yok/Hayır/- değilse) işlem otomatik eklenir. Özellik1,Özellik2=KOD | ...
OzellikKurallari=Isıl İşlem,Isil Islem,Sertlik,Sertleştirme,Islah=ISIL|Taşlama,Taslama=TASLAMA|Boya,RAL,Renk=BOYA|Galvaniz=GALVANIZ|Kaplama=KAPLAMA

[Testere]
Guc_kW=1.5
BeklemeGucu_kW=0.4
Verim=0.75

[Sac]
; FASON: lazer kesimi dışarı yaptırıyorsanız (metre/delme/büküm fiyatı ile)
; ICERDE: kendi lazer ve abkantınızda elektrik + gaz hesabı
Mod=FASON
; Levhadan parça yerleşim verimi (fire dahil malzeme = net / verim)
YerlesimVerimi=0.80
; ---- FASON fiyatları (ÖRNEK, TL) ----
FasonKesim_TL_m=8
FasonDelme_TL_adet=0.5
FasonBukum_TL_adet=6
; Kalınlık çarpanı: fason metre fiyatı bu kalınlığın üstünde (mm) kalınlık/referans oranıyla artar
FasonReferansKalinlik_mm=2
; ---- ICERDE ----
; Fiber lazer toplam şebeke gücü kesimde: kaynak (verim ~%35) + chiller + eksenler
LazerToplamGuc_kW=18
LazerBeklemeGucu_kW=5
DelmeSuresi_sn=1.0
KesimArasiHareket_sn=0.8
; Yardımcı gaz (paslanmaz/alüminyumda N2, çelikte O2)
GazTuketimi_m3_saat=12
GazFiyati_TL_m3=25
AbkantGuc_kW=7.5
AbkantBeklemeGucu_kW=1.5
BukumSuresi_sn=12

[Kaynak]
; TIG veya MIG
Yontem=TIG
; Köşe kaynağı boğaz kalınlığı a (mm). Kesit = a^2 (+%10 taşma)
DikisKalinligi_a_mm=3
; Profil uçlarında çevrenin ne kadarı kaynaklanır (1 = tam çevre, 0.5 = yarısı)
KaynakOrani=0.6
; Sac parçalar kaynaklı montajda ise, kenar uzunluğunun bu oranı dikiş sayılır (özellik yoksa)
SacKaynakOrani=0.0
Verim=0.85
BeklemeGucu_kW=0.3
TIG_Akim_A=130
TIG_Gerilim_V=13
TIG_Biriktirme_kg_saat=0.8
TIG_GazDebisi_L_dk=10
TIG_TelFiyati_TL_kg=900
MIG_Akim_A=200
MIG_Gerilim_V=22
MIG_Biriktirme_kg_saat=2.8
MIG_GazDebisi_L_dk=14
MIG_TelFiyati_TL_kg=120
; Gaz fiyatı TL/litre (ör. 10 m3 argon tüpü fiyatı / 10000)
GazFiyati_TL_L=0.25
TelVerimi=0.95

[InternetFiyat]
; Satın alma parçaları için internetten tahmini fiyat (program her seferinde onay sorar)
; Kaynak: Ad | arama adresi ({q} = arama metni). Site yapısı değişirse buradan değiştirin/ekleyin.
Kaynak1=Akakçe|https://www.akakce.com/arama/?q={q}
Kaynak2=n11|https://www.n11.com/arama?q={q}
Kaynak3=Yandex Alışveriş|https://yandex.com.tr/shopping/search?text={q}
; İlan fiyatları KDV dahildir; maliyette KDV hariç kullanmak için 1
KDVDus=1
KDVOrani=0.20

[Dokum]
; Döküm parçalarda kaba işleme payı: parça hacminin bu oranı talaş olarak kaldırılır (frezede)
DokumIslemeOrani=0.05
";

        // Sütunlar: Ad;Anahtarlar(| ile);Yogunluk kg/dm3;Fiyat/kg;ParaBirimi;kc N/mm2;
        // TornaVcKaba m/dk;TornaFKaba mm/dev;TornaApKaba mm;TornaVcInce;TornaFInce;
        // FrezeMRR cm3/dk;FrezeInce cm2/dk;MatkapVc m/dk;MatkapF mm/dev;TestereHiz cm2/dk;LazerGrubu
        // Sıra önemlidir: ilk eşleşen kullanılır (316, 304'ten önce).
        public const string MALZEME =
@"Ad;Anahtarlar;Yogunluk;Fiyat;ParaBirimi;kc;TornaVcKaba;TornaFKaba;TornaApKaba;TornaVcInce;TornaFInce;FrezeMRR;FrezeInce;MatkapVc;MatkapF;TestereHiz;LazerGrubu
# FİYATLAR ÖRNEKTİR - kendi tedarikçinizin kg fiyatını yazın. ParaBirimi: TL, USD veya EUR
Paslanmaz AISI 316;316|316l|1.4401|1.4404|x2crnimo;7.98;4.20;USD;2600;140;0.25;2.0;170;0.10;18;90;11;0.10;10;PASLANMAZ
Paslanmaz AISI 304;304|304l|1.4301|1.4307|x5crni|stainless|paslanmaz|inox|aisi 430|430;7.93;3.20;USD;2500;150;0.25;2.0;180;0.10;20;100;12;0.10;12;PASLANMAZ
Islah Çeliği C45 / 42CrMo4;c45|1045|ck45|1.0503|4140|42crmo4|1.7225|4340|34crnimo6|1.2379|1.2344|takım çeliği;7.85;1.20;USD;2200;180;0.28;2.5;220;0.12;35;150;22;0.15;25;CELIK
Yapı Çeliği S235 / St37;s235|s235jr|st37|st 37|st-37|1020|1015|1010|plain carbon|düz karbon|dkp|hrp|1.0038|s275|s355|st52|st 52|steel|çelik;7.85;0.85;USD;1900;200;0.30;2.5;250;0.12;45;180;25;0.15;30;CELIK
Alüminyum;6061|6082|6063|7075|5754|5083|1050|alüminyum|aluminum|aluminium|alu|almg|almgsi;2.70;4.50;USD;800;400;0.30;3.0;500;0.12;150;400;80;0.20;80;ALUMINYUM
Pirinç / Bronz;pirinç|brass|cuzn|cuzn39pb3|bronz|bronze|cusn;8.50;9.00;USD;800;250;0.25;2.0;300;0.10;80;250;60;0.15;50;DIGER
Dökme Demir GG / GGG;gg|gg20|gg25|ggg|ggg40|ggg50|cast iron|dökme|döküm|grey iron|gray iron|ductile|malleable;7.20;1.40;USD;1300;150;0.30;2.5;180;0.12;40;150;20;0.18;25;DIGER
POM (Delrin);pom|pom-c|delrin|acetal|asetal;1.41;4.50;USD;300;300;0.30;3.0;400;0.15;200;500;60;0.20;100;PLASTIK
PE / PE1000;pe|hdpe|uhmw|uhmwpe|pe1000|pe500|pe300|polietilen|polyethylene;0.95;3.80;USD;200;300;0.30;3.0;400;0.15;250;500;60;0.20;120;PLASTIK
Poliamid (Kestamid);pa|pa6|pa66|nylon|naylon|kestamid|poliamid|polyamide;1.15;4.80;USD;300;300;0.30;3.0;400;0.15;200;500;60;0.20;100;PLASTIK
PP / PVC / Diğer plastik;pp|polypropylene|polipropilen|pvc|abs|pc|polycarbonate|polikarbonat|ptfe|teflon|pmma|akrilik|acrylic;1.20;3.50;USD;250;300;0.30;3.0;400;0.15;200;500;60;0.20;100;PLASTIK
Kauçuk;rubber|kauçuk|epdm|nbr|silikon|silicone|vulkollan|poliüretan|polyurethane|pu;1.20;6.00;USD;200;200;0.30;2.0;250;0.15;150;400;40;0.20;80;PLASTIK
Varsayılan (malzeme atanmamış);*;7.85;1.00;USD;2000;180;0.28;2.5;220;0.12;35;150;22;0.15;25;CELIK
";

        // Fiber lazer (~3 kW) tipik kesme hızları, m/dk. Kendi firmanızın/tezgahınızın değerleriyle değiştirin.
        public const string LAZER =
@"Grup;Kalinlik_mm;Hiz_m_dk
CELIK;0.8;35
CELIK;1;28
CELIK;1.5;20
CELIK;2;11
CELIK;3;5.5
CELIK;4;3.8
CELIK;5;3.0
CELIK;6;2.5
CELIK;8;1.6
CELIK;10;1.1
CELIK;12;0.9
CELIK;15;0.7
CELIK;20;0.5
PASLANMAZ;0.8;35
PASLANMAZ;1;25
PASLANMAZ;1.5;15
PASLANMAZ;2;9
PASLANMAZ;3;4.5
PASLANMAZ;4;2.5
PASLANMAZ;5;1.6
PASLANMAZ;6;1.1
PASLANMAZ;8;0.6
PASLANMAZ;10;0.35
ALUMINYUM;1;20
ALUMINYUM;2;8
ALUMINYUM;3;4
ALUMINYUM;4;2.5
ALUMINYUM;5;1.5
ALUMINYUM;6;0.9
ALUMINYUM;8;0.5
DIGER;1;15
DIGER;2;6
DIGER;3;3
DIGER;5;1.2
";

        public const string SATINALMA =
@"Anahtar;Fiyat;ParaBirimi;Aciklama
# Anahtar = SolidWorks dosya adı (uzantısız) veya dosyaadi|konfigürasyon (Toolbox cıvatalar için)
# Program fiyatı olmayan satın alma parçalarını sarı gösterir; tabloya yazıp 'Fiyatları Kaydet' derseniz buraya eklenir.
# Parçanın kendi özel özelliğinde FIYAT ve PARA_BIRIMI varsa öncelik onundur.
";
    }
}
