# Besper LOD Tool 0.2.1

Prop modunda eşit veya geçersiz geçiş mesafelerini düzeltme varsayılan olarak açıktır. Üretim sırasında sıralı mesafeler korunur. Eşit 9998 değerleri High / Medium / Low için 30 / 60 / 9998 olur. Son aktif seviyenin geçerli üst sınırı korunur. Bu değerler örnek başlangıç ayarlarıdır. Seçeneği kapatarak otomatik düzeltmeyi devre dışı bırakabilirsiniz. CLI için --keep-distances kullanın.

Önceden üretilen dosyaları güncellemek için mevcut seviyeleri yeniden üretmeyi açın ve boş bir çıktı klasörü seçin. Hata klasörüne yönlendirilenlerde orijinal kopyalanır. YDR içindeki seviyeler ayrı dosyalar olarak yazılmaz. YMAP ve YTYP ayarları değiştirilmez.

# Besper LOD Tool 0.2.0

**Dosya türü** menüsünden Kıyafet (.ydd) veya Prop (.ydr) seçin. Varsayılan Kıyafet modudur. Her işlem yalnızca seçilen uzantıyı tarar. Aynı klasördeki YLD koruması kıyafet moduna özeldir.

Prop modu, bağımsız GTA V Legacy YDR dosyasının içindeki High geometrisinden Medium ve/veya Low üretir. Mevcut LOD’ları değiştirmek için yeniden üretme kutusunu işaretleyin. Kapalı seviyeler korunur. Dosya yeniden açıldığında High, materyaller, gömülü dokular, çarpışma ve ışık verileri kontrol edilir. Harici YTD, YBN, YTYP ve YMAP dosyaları işlenmez. Harita LOD hiyerarşisi ve mesafeleri ayrıca ayarlanmalıdır. YFT ve Enhanced desteklenmez.

Komut satırında `--props` ile YDR moduna geçilir. Örnek kullanım
`Besper.Lod.Cli input output --props --medium 50 --low 20 --replace`

# v0.1.9.1 — Sonuç listesi düzeltmesi

İşlem sonunda ve kayıtlı rapor açılırken çıkan “Cannot change or check the contents or Current position of CollectionView while Refresh is being deferred” hatası düzeltildi. LOD üretim algoritması ve ayarlar değişmedi.

# v0.1.9 — Bağımsız Medium / Low seçimi

Medium ve Low ayrı ayrı açılıp kapatılabilir. Varsayılan olarak ikisi de açıktır. Kapalı seviyeler korunur; kaynakta yoksa oluşturulmaz. Yeniden üretme, merge ve zorla üretme yalnızca seçili seviyelerde uygulanır. İkisi de kapalıyken işlem başlatılamaz. CLI: `--no-medium` veya `--no-low`.

# Besper LOD Tool 0.1.8

GTA V **Legacy / FiveM** YDD ve YDR dosyalarından toplu Medium ve Low LOD üretimi.
Windows 10/11 x64; Blender, Sollumz veya ayrı .NET kurulumu gerektirmez.

## 0.1.8: Açık/koyu tema ve adım adım kurulum

Dil seçiminin **hemen solundaki ay/güneş ikonuna** tıklayarak açık ve koyu tema arasında
geçiş yap. Tema anında uygulanır ve sonraki açılış için saklanır. Tercih dosyası
`%LOCALAPPDATA%/BesperLodTool/theme.json`; dil ve hata kuralı dosyalarından ayrıdır.
İlk açılışta açık tema kullanılır. Uygulama içindeki ayarlar, metin alanları, listeler,
sonuç tablosu ve hata kuralları penceresi temaya uyar. Windows'un klasör seçicisi,
başlık çubuğu ve sistem mesaj kutuları Windows görünümünü kullanır.

Her işlem dört adımda hazırlanır:

1. **Kaynak klasör:** Klasör seçilince çıktı adımı açılır. Yolu elle yazarsan Devam'a bas.
2. **Çıktı klasörü:** Kaynak yoluna `_LOD` eklenerek bir öneri sunulur. Bu yolu Devam ile
   onayla veya başka klasör seç; ardından hata filtreleme adımı açılır.
3. **Hata filtreleme ve yönlendirme:** Hata klasörünü/kurallarını ayarla veya mevcut
   kurallarla Devam'a bas. Hata klasörü boşsa otomatik `_Hatalar` konumu kullanılır.
4. **LOD oranları ve isteğe bağlı seçenekler:** Oranları ve seçenekleri ayarlayıp LOD üretimini başlat.

- Henüz ulaşılmamış adımlar kapalıdır; önceki adımlar yeniden açılabilir. Bir klasör yolunu
  değiştirince sonraki adımların onayı sıfırlanır. Çıktı/hata yolları doğrulanmadan ilerlenmez.
- Alt klasör, yeniden üretme, merge, saç modu ve zorlama seçenekleri ayrı vektör ikonları taşır.
- Dosya durum listesi, hata/uyarı ayrıntıları ve ilerleme bölümü ilk işlem başlayana kadar gizlidir.
  **Rapor aç** isteği sonuç ekranını doğrudan açar; modeller yeniden işlenmez.
- İşlem bittikten veya durdurulduktan sonra **Yeni işlem** kaynak adımına döndürür.
  Klasör alanları ve ekrandaki sonuçlar temizlenir; diskteki dosyalar silinmez.
  Dil, tema, hata kuralları ve mevcut oturumun LOD seçenekleri korunur.
- İşlem sürerken Yeni işlem ve klasör/adım değişiklikleri kapalıdır. Tema değiştirilebilir.
- Model üretimi, High koruması, merge ve hata yönlendirme algoritmaları değişmedi.

Otomatik kontroller ve Windows test komutları `TEST_SONUCU.txt` içinde bulunur.
Windows arayüzü bu Linux ortamında çalıştırılmadı; derleme ve yapısal kontroller yapıldı.

## 0.1.7.1: Tablo başlıklarının dil değişimi

Sonuç tablosundaki Dosya / Durum / Kopyalama / Açıklama başlıkları artık dil seçildiği
anda açıkça güncellenir. Kaydedilmiş dille açılışta da aynı güncelleme uygulanır.
Hata kuralları tablosunun üç başlığı pencere açılırken seçilen dilden atanır.
WPF sütunlarının otomatik kaynak güncellemesine bağımlılık kaldırıldı.
Model üretimi, sonuçlar ve kullanıcı tercih dosyalarının biçimi aynı kalır.

## 0.1.7: Dil seçimi

Ana pencerenin **sağ üstündeki Dil** listesinden Türkçe, English, Deutsch, Français,
Italiano, Español veya Русский seç. Arayüz hemen güncellenir; yeniden başlatmak gerekmez.
Seçim `%LOCALAPPDATA%/BesperLodTool/language.json` dosyasında sonraki açılışlar için saklanır.
İlk açılışta Türkçe kullanılır; geçersiz/kayıp tercih dosyasında da Türkçeye dönülür.

- Düğmeler, ayarlar, hata kuralları, sonuç durumları, filtreler ve ayrıntı başlıkları çevrilir.
- Var olan sonuçlar seçilen dilde yeniden görüntülenir. Klasörler, oranlar, arama ve kurallar korunur.
- Dosyaya özel **orijinal teknik mesajlar ve kaynak uyarıları** teşhis bilgisi kaybolmaması için
  aynen gösterilir. Hata türünün genel açıklaması seçilen dilde sunulur.
- Dil seçimi işlem veya rapor yüklemesi sürerken geçici olarak kapalıdır.
- JSON/CSV raporlarının iç durumları ve CLI çıktısı mevcut Türkçe biçimini korur;
  dil seçimi model üretimi, High koruması, merge veya hata yönlendirmesini değiştirmez.
- `locales/tr.json`, `en.json`, `de.json`, `fr.json`, `it.json`, `es.json`, `ru.json` uygulamanın
  çevirileridir. Program kapalıyken düzenlenebilir; `{0}` gibi yer tutucuları koru.
  Dosya eksik/bozuksa gömülü çeviri kullanılır. Geçersiz yer tutuculu satır atlanır.
  Paketin diğer dil klasörleri .NET bileşenlerine aittir; uygulama çevirileri değildir.
- v0.1.6.1 kural penceresi düzeltmesi korunmuştur.

## 0.1.6.1: Kural penceresi açılış düzeltmesi

- Kural listesindeki `RowHeight="Auto"` kaldırıldı; WPF'nin varsayılan otomatik satır yüksekliği kullanılıyor.
  Bu özellik double türündedir; açık `Auto` metni yükleme sırasında dönüştürme hatası oluşturabilir.
- Salt okunur açıklama alanları tek yönlü, seçim kutuları çift yönlü bağlandı.
- Kural penceresi açılışında/işleminde hata olursa ana pencere açık kalır; tamamlanmamış kural değişiklikleri uygulanmaz.
- Hata ayrıntıları mesajda gösterilir ve `%LOCALAPPDATA%/BesperLodTool/logs` altında kaydedilir.
  Buraya yazılamazsa geçici klasör denenir. Kayıt yolu hata mesajında görünür.
- Bu sürüm kural penceresini düzeltir; model üretimi ve kopyalama kurallarının davranışı aynı kalır.
- Windows paketi derlenmiştir; bu Linux ortamında Windows penceresi çalıştırılamadı.

## 0.1.6: Hata klasörü ve tür bazında yönlendirme

Program artık sonuç klasörünün dışında bir **hata klasörü** de oluşturur. Alanı boş bırakırsan çıktı
klasörünün yanına `_Hatalar` eklenir: örneğin `Kiyafet_LOD` ve `Kiyafet_LOD_Hatalar`.
İstersen ayrı bir konum seçebilirsin. Girdi, çıktı ve hata klasörleri farklı ve iç içe olmayan konumlar olmalıdır.

**Hata türleri / kurallar** düğmesinde her tür için **Çıktıya gönder** işaretini seç:

| Seçim | Ne kopyalanır? |
|---|---|
| İşaretli, LOD üretilebildi | Doğrulanmış LOD'lu model çıktı klasörüne |
| İşaretli, üretim başarısız veya işlem atlandı | Kaynak/orijinal model değiştirilmeden çıktı klasörüne |
| İşaretli değil | Kaynak/orijinal model hata klasörüne; o dosyanın üretilmiş LOD'u çıktıya gönderilmez |

Gerçek hataların tümü ve YLD nedeniyle atlananlar varsayılan olarak hata klasörüne gider.
**Hedef sınırlı**, **Zorlandı** ve **Medium / Low zaten mevcut** varsayılan olarak çıktıya gider.
Normal başarılı üretim her zaman çıktı klasörüne gider. Zorlamayla aşılmış kaynak uyarıları ayrı bir
üretim hatası sayılmaz; işlem başarılıysa `Zorlandı` kuralı uygulanır. İlk oluşan ve üretimi durduran
hata, dosyanın hata kategorisini belirler.

Seçilebilir türler: biçim/sürüm/boyut, High/model/materyal yapısı, vertex sayısı sınırı,
geometri/buffer sayaçları, üçgen indeksleri, konum/UV/normal verisi, kemik/ağırlık verisi,
desteklenmeyen vertex/akış yapısı, merge, sadeleştirme, kaydetme/yeniden açma doğrulaması,
dosya okuma/yazma/erişim, YLD nedeniyle atlama, diğer hatalar, hedef sınırlı, zorlandı,
LOD'ların zaten mevcut olması.

- Kaynak dosyalar **taşınmaz veya silinmez**. Alt klasör yapısı korunur; aynı adlı modeller karışmaz.
- Orijinali çıktıya kopyalamak modelin hatasını düzeltmez ve yeni LOD üretildiği anlamına gelmez.
  Üretim başarısızsa durum **Hata** kalır. Sağ panelde **Orijinal kopyalandı**, hedef ve tam yol görünür.
- Okuma/izin/disk sorunları kopyalamayı da engelleyebilir. **Kopyalanamadı** bilgisi açıkça raporlanır.
- Var olan hedef dosyaların üzerine yazılmaz. Çıktıda zaten bulunan dosya baştan atlanır.
  Yeni kuralları tüm dosyalara uygulamak için yeni/boş çıktı ve hata klasörü kullan.
- Kuralları **Uygula** ile onayladığında sonraki program açılışları için de kaydedilir.
  İptal/Vazgeç değişiklik yapmaz. Ayar dosyası `%LOCALAPPDATA%/BesperLodTool/routing.json`.
- Sonuç filtresinde **Hata klasörüne ayrılan**, **Çıktıya kopyalanan**, **Çıktıda orijinal** ve
  **Kopyalanamayan** seçenekleri bulunur. Alttaki düğmeyle hata klasörünü açabilirsin.
- Kopyalanan dosyalar seçilen moda göre `.ydd` veya `.ydr` modellerdir; YTD/YLD/YMT gibi eşlik eden dosyalar kopyalanmaz.
- JSON/CSV raporları çıktı klasöründe kalır. Yeni JSON'da `routing`, dosya bazında `Issue` ve `Delivery`
  alanları vardır. Eski raporlar açılabilir; **Rapor aç** hiçbir dosyayı kopyalamaz veya taşımaz.
- İşlem önce geçici dosyada doğrulanır, sonra seçilen klasöre aktarılır. Kopyalama/iptal sırasında
  tamamlanmamış hedef YDD bırakılmaz. Kaynak High ve önceki merge/LOD davranışı korunur.

Bu sürümde **194 otomatik kontrol geçti**; hata sınıflandırması, kural yönlendirmesi, orijinal
fallback, dosya çakışmaları, alt klasörler, iptal, rapor uyumluluğu ve önceki sentetik LOD/merge testleri dahil.
Windows arayüzü etkileşimleri ve oyun içi görsel sonuçlar bu Linux ortamında test edilmedi.

## 0.1.5: Medium / Low için Merge by Distance

**Yakın noktaları birleştir (yalnız Medium / Low)** isteğe bağlıdır; varsayılan kapalıdır.
Mesafe alanının başlangıç değeri **0.0001** model birimidir (yüzde değil). Nokta veya virgül girilebilir.

İşlem sırası: **High → özel çalışma kopyası → mesafeye göre merge → Medium/Low sadeleştirmesi**.
Medium ve Low, High'dan ayrı ayrı hazırlanır. High'ın vertex/indeks payload'ına merge uygulanmaz.
Kaynak model dosyasına yazılmaz. Dosya yeniden paketlendiğinden tüm çıktı dosyasının byte düzeyinde
kaynağa eşit olması beklenmez; önceki sayaç/stride normalleştirme davranışı devam eder.

- Yakın noktalar aynı konuma getirilir. Bir noktanın hareketi belirtilen mesafeyi aşmaz;
  yakınlık zincirleri uzak noktaları birbirine sürüklemez. Temsilci kaynak noktası deterministik seçilir.
- UV, normal, renk, tangent ve kemik verileri korunur. YDD bunları vertex başına sakladığı için
  UV/normal ayrımı gereken yerlerde aynı konumda birden fazla vertex kaydı kalabilir.
  Bütün özellikleri aynı kayıtlar tek indekste birleştirilir. Bu yüzden konumların birleşmesi,
  vertex sayısının aynı miktarda azalacağı anlamına gelmez.
- **Kemik indeks/ağırlık byte'ları farklı noktalar birleştirilmez**; zorlama açıkken de bu merge kuralı geçerlidir.
  Sonraki zorlamalı sadeleştirme kendi mevcut kalite korumasız davranışını sürdürür.
- Her geometri/materyalin içinde çalışır; farklı materyaller, modeller veya drawable'lar arasında kaynak yapmaz.
- Merge sonrası sıfır alanlı üçgenler temizlenir. Bir geometride geçerli üçgen kalmazsa dosya Hata olur;
  mesafeyi küçültmek veya merge seçeneğini kapatmak gerekir. Aynı alanı paylaşan ters yüzler korunur.
- Hedef üçgen yüzdeleri **orijinal High üçgen sayısına göre** hesaplanır; merge sonrası sayıya tekrar yüzde uygulanmaz.
- Hata/ayrıntı paneli mesafeyi, ortak konuma alınan/yeri değişen kayıtları, korunan ayrımları ve temizlenen
  üçgenleri gösterir. Sadeleştirme hata ölçüsü, merge sırasında yapılan hareketi içermez.
- Mevcut Medium/Low varsa, birleştirme uygulamak için **Mevcut Medium / Low LOD'ları yeniden üret** seçilir.
  Yenilenmeyen seviyeler ve Very Low korunur. Mevcut çıktı dosyaları yine atlanır; yeni/boş çıktı klasörü kullan.

Mesafeyi düşük tut: çok yüksek değerler yakın ama ayrı yüzeyleri birleştirebilir. Merge, kopuk yakın
noktaların neden olduğu açılmaları azaltabilir; tüm yırtılmaları giderme garantisi değildir.
Özellikle **Hedef oranı zorla** modunun son çare yüz silmesi yine delikler oluşturabilir.

0.1.5 sürümünde 294 kontrol geçti: iki gerçek saç YDD'si standart/saç/zorlama modlarında merge ile işlenip yeniden açıldı;
High geometri imzaları ve kaynak dosyalar aynı kaldı. Sentetik kopuk yüzey, UV/normal ayrımları,
kemik ağırlıkları, mesafe sınırı, iptal ve hedef hesabı testleri de geçti.
Windows arayüzü etkileşimleri ve oyun içi görsel kalite bu Linux ortamında test edilmedi.

## 0.1.4: Arayüzde hata ve ayrıntılar

- **Göster → Hatalar** yalnızca üretilemeyen dosyaları listeler; `Zorlandı` ve `Hedef sınırlı` ayrı filtrelerdir.
- Bir dosyayı seçince sağ panelde tam mesaj, kaynak uyarıları, üçgen sayıları ve geometri ayrıntıları görünür.
- Arama kutusu dosya adında, mesajlarda ve uyarılarda arar. Panelde metin seçilebilir ve kaydırılabilir.
- **Ayrıntıyı kopyala** seçili dosyayı; **Tüm hataları kopyala** arama/filtre ne olursa olsun bütün `Hata` kayıtlarını kopyalar.
- **Rapor aç** ile önceki JSON raporunu yükleyebilirsin. Modelleri yeniden işlemez, raporu değiştirmez.
- İşlem bittiğinde hata varsa ve başka bir filtre/arama seçilmemişse Hatalar filtresi açılır.
- Ayarlar, sonuçlara yer açmak için işlem başında kapanır; üstteki **Klasörler ve LOD ayarları** başlığıyla tekrar açılır.
- JSON/CSV dosyaları yedek olarak yazılmaya devam eder; hataları okumak için dosya açman gerekmez.
- Bu arayüz güncellemesi LOD üretim algoritmasını değiştirmedi.

## 0.1.3: Hedef oranı zorla

**Hedef oranı zorla (kalite korumalarını yok say)** isteğe bağlıdır ve varsayılan olarak **kapalıdır**.
Kapalıyken 0.1.2'nin standart / saç modu davranışı devam eder.

Açıldığında:

- Medium ve Low yüzdeleri her geometri için bir **üst üçgen sınırı** olur: `max(1, floor(High üçgen × oran))`.
  Sonuç tam bu sayıda veya daha az olabilir. Her materyal/geometri için en az bir üçgen bırakılır.
  Çok sayıda küçük geometri olan bir dosyada toplam yüzde, bu minimum nedeniyle farklı olabilir.
- Hata sınırı, açık kenar, UV/normal ayrımı ve kemik geçişi kilitleri azaltmayı durdurmaz.
  Arayüzde hata sınırı ve saç modu alanları pasifleşir; zorlama kapatılınca önceki değerleri geri gelir.
- Önce korumasız sadeleştirme ve küçük ayrık parçaların kaldırılması denenir. Yetmezse topolojiyi
  korumayan kümelendirme denenir. Hâlâ sınır aşılıyorsa **son çare olarak büyük yüzler seçilip diğerleri silinir**.
- Bu işlem **delikler, kaybolan parçalar, doku/siluet ve animasyon bozulmaları** oluşturabilir.
  Toplam yüz sayısının tutması, görünümün veya oyundaki davranışın doğru olduğunu göstermez.
- Okunabilir dizilere göre geometri/buffer sayaçları düzeltilebilir. Özel vertex buffer bayrakları,
  farklı ikincil akışlar ve eksik/farklı primitive işaretleri üretimi engellemez.
  Yeni LOD ana vertex akışından, üçlü indeksler üçgen kabul edilerek standart buffer bayrağıyla yazılır.
- UV/normal/renk veya kemik ağırlığı kalitesi denetlenmez; kalan vertex kayıtları kaynaktan kopyalanır.
  Geçersiz kaynak kemik verisini otomatik düzeltmez. High payload verisi korunur; yalnızca türetilebilir
  sayaç/stride başlıkları gerektiğinde düzeltilir. Kaynak dosyanın kendisine yazılmaz.
- Aynı klasörde YLD varsa klasör engeli aşılır ve rapora uyarı eklenir. **YLD fizik verisi güncellenmez**;
  üretilen LOD ile uyumsuz kalabilir.
- Sonuç **Zorlandı** durumunda gösterilir. Kullanılan yöntem ve yok sayılan/düzeltilen uyarılar JSON raporundadır.

Bu seçenek bütün hataları gizleyen bir `catch` değildir. Dosya okunamıyorsa, High yoksa, vertex düzeni
çözülemiyorsa, kayıtlar eksikse, konumlar NaN/sonsuzsa veya indeksler vertex sınırı dışındaysa model
oluşturulamaz. Legacy sürüm, model/materyal yapısı, dosya boyutu ve yeniden açma/doğrulama kontrolleri
kalır. Bu tür dosyalar **Hata** olarak raporlanır; sonraki dosyalara devam edilir.

## Kullanım

1. Windows ZIP'ini tamamen bir klasöre çıkar ve `BesperLodTool.exe` dosyasını aç.
2. Seçilen türdeki modellerin bulunduğu **girdi klasörünü**, ardından farklı ve iç içe olmayan bir **çıktı klasörünü** seç.
3. Medium ve Low oranlarını gir. Örneğin Medium `50`, Low `20`, kaynak üçgenlerin en fazla yaklaşık
   yarısını ve beşte birini hedefler. `0 < Low < Medium < 100` olmalıdır.
4. Korumaları yok saymak istiyorsan **Hedef oranı zorla** seçeneğini aç.
5. Girdi dosyalarında LOD varsa **Mevcut Medium / Low LOD'ları yeniden üret** seçeneğini de aç.
6. İstersen **Hata klasörü** seç; **Hata türleri / kurallar** penceresinde hangi türlerin çıktıya gideceğini belirle.
7. **LOD üretimini başlat** düğmesine bas.

Mevcut çıktı dosyalarının üzerine hiçbir modda yazılmaz. Yeni ayarları denemek için **yeni/boş çıktı
klasörü** kullan. Zorlama seçeneği, mevcut LOD'ları yenileme ve çıktı dosyasına yazmama tercihlerini değiştirmez.

## Diğer ayarlar

| Ayar | Varsayılan | Anlamı |
|---|---:|---|
| Medium | %50 | High üçgen sayısının yaklaşık yarısı |
| Low | %20 | High üçgen sayısının yaklaşık beşte biri |
| Hata sınırı | %2 | Normal / saç modunda yaklaşık geometri ve vertex özelliği hatası; en fazla %100 |
| Yakın noktaları birleştir | Kapalı | Medium/Low kopyalarını sadeleştirmeden önce birleştirir; High korunur |
| Merge mesafesi | 0.0001 | Modelin yerel koordinat biriminde yakınlık sınırı |
| Saç / ayrık yüzey modu | Kapalı | Açık kenar ve UV/normal ayrımı korumasını gevşetir; kemik geçişlerini korur |
| Hedef oranı zorla | Kapalı | Kalite sınırları yerine üçgen üst sınırını önceliklendirir |
| Alt klasörler | Açık | Göreli klasör yapısını koruyarak alt klasörleri işler |
| Mevcut LOD'ları yeniden üret | Kapalı | Kapalıyken yalnızca eksik Medium / Low üretilir |

Standart modda geometri birleşim sınırları kilitlidir. Dikişleri birleşen kıyafetler için bu mod uygundur.
Saç modu, saç gibi ayrık yüzeyleri daha fazla azaltabilir; siluet/doku kenarları yine değişebilir.
Normal ve saç modunda hedefe ulaşılamaması **Hedef sınırlı** durumudur; bu sonuçlar üretilmiş dosyalardır.
Hata yüzdesi, animasyonlardaki görünüm veya maksimum deformasyon garantisi değildir.

Her iki yeni seviye High'dan hesaplanır. Aynı işlemde üretilen Low, Medium'dan büyük çıkarsa o parçanın
Medium sonucu Low için de kullanılır. Zaten var olan ve yenilenmeyen LOD'lara dokunulmaz.

## Çıktı ve rapor

- High vertex/indeks payload'ı, iskelet, materyaller/dokular ve mevcut Very Low korunur.
- Kalan vertex kayıtları UV, normal, renk, tangent ve kemik verileriyle byte düzeyinde kopyalanır.
  Zorlamada hangi vertexlerin birlikte bir üçgen oluşturacağına ilişkin korumalar kaldırılır.
- Model bellekte kaydedilip yeniden açılır. Geometri, High/ikincil stream verisi, shader/iskelet/doku ve
  LOD bayrakları karşılaştırılır. Bu işlem oyun içi görsel doğrulama değildir.
- Kaynak dosyalara yazılmaz; üretilen LOD ancak doğrulama tamamlanınca aktarılır. Seçilmiş hata türlerinde orijinal kopyası ayrıca kullanılabilir.
- CSV özet, JSON geometri başına ayrıntı içerir. Normal başarı `Tamamlandı`, hedefe ulaşamayan başarı
  `Hedef sınırlı`, zorlamalı başarı `Zorlandı`, işlenemeyen dosya `Hata`, işlenmesi gerekmeyen dosya `Atlandı`dır.
- JSON `options.ForceTarget`, zorlama seçimini kaydeder. Bu değer açıkken `MaxError` ve `HairMode`
  kalite sınırı olarak uygulanmaz. Arayüz/CLI bu modda kullanılmayan MaxError alanına varsayılan değer yazar.
- `Details[].Method`: `Standard`, `ForcedSimplify`, `ForcedCluster`, `ForcedFaceSelection`, `MergeOnly` veya `ForcedMergeOnly`.
- `Details[].Merge`: merge uygulanmışsa istatistikler; eski raporlarda ve merge kapalıyken null.
- `MergeOnly` / `ForcedMergeOnly`: merge temizliği hedefi zaten sağladığı için ek sadeleştirme yapılmadı.
- `ForcedSimplify`: korumasız geometri sadeleştirme ve ayrık parça kaldırma.
  `ForcedCluster`: topolojiyi korumayan kümelendirme. Bu iki yöntemde `Error` sadece konum ölçüsüdür.
- `ForcedFaceSelection`: son çare yüz silme. `ErrorMeasured=false` olduğunda **Error alanındaki 0,
  sıfır hata anlamına gelmez; ölçüm yoktur**. `Note` bunu açıklar. Kaynak uyarıları `Warnings` içindedir.
- YTD, YMT, YFT, YLD ve `fxmanifest.lua` oluşturulmaz veya taşınmaz.

## Destek kapsamı ve doğrulama

RSC7 / sürüm 165 Legacy YDD / YDR; standart GTAV1 vertex düzeni ve Float3 konumlar.
Birden fazla drawable/model/materyal desteklenir. Kaynak geometri başına 3–65535 vertex,
128 MiB sıkıştırılmış dosya ve 512 MiB bildirilen kaynak boyutu sınırları vardır.
Boş/eksik High, desteklenmeyen vertex düzenleri, geçersiz indeksler ve ek model blokları işlenmez.

0.1.4 için Linux x64 üzerinde **106 kontrol geçti**: sentetik LOD testleri, rapor ayrıştırma, filtreleme,
metin oluşturma ve mevcut 544 kayıtlı rapor kontrolü. Windows x64 WPF paketi başarıyla derlendi.
Windows arayüzü etkileşimleri bu Linux ortamında çalıştırılmadı.

Önceki 0.1.3 çekirdeği Linux x64 üzerinde **175 kontrolle** doğrulandı. Önceki standart/saç modu testleri,
yeni zorlama testleri ve sağlanan iki gerçek YDD dahildir. Zorlamalı %40 Medium / %1 Low örnekleri:

| Dosya | High | Medium | Low |
|---|---:|---:|---:|
| hair_032_u.ydd | 40.604 | 16.238 | 229 |
| hair_035_u.ydd | 20.587 | 8.121 | 205 |

Bunlar üst sınıra ulaşıldığını gösterir; görsel kalite sonucu değildir. Windows x64 WPF paketi derlenir;
Windows uygulama açılışı ve GTA V / FiveM görünümü bu ortamda test edilmedi. Ayrıntılar `TEST_SONUCU.txt` içindedir.

## Derleme ve CLI

.NET 8 SDK ile Windows üzerinde:

```powershell
./build.ps1
```

Çıktı `dist/BesperLodTool` klasöründedir. Üçüncü taraf DLL'ler `third_party`, lisanslar `licenses`,
kaynak revizyonları `DEPENDENCIES.json` içindedir.

```powershell
dotnet run --project tests/Besper.Lod.Tests -c Release
# İsteğe bağlı gerçek YDD testleri; çıktı klasörü yeni olmalı:
dotnet run --project tests/Besper.Lod.Tests -c Release -- "D:\TestSonuclari" "D:\OrnekYDD"
# Normal üretim:
dotnet run --project src/Besper.Lod.Cli -c Release -- "D:\Kiyafetler" "D:\LOD" --medium 50 --low 20 --error 2
# Merge ile standart üretim:
dotnet run --project src/Besper.Lod.Cli -c Release -- "D:\Kiyafetler" "D:\LOD_Merge" --medium 50 --low 20 --replace --merge --merge-distance 0.0001
# Zorlamalı üretim:
dotnet run --project src/Besper.Lod.Cli -c Release -- "D:\Kiyafetler" "D:\LOD_Zorla" --medium 50 --low 20 --replace --force-target
```

CLI ayıklama örneği:

```powershell
dotnet run --project src/Besper.Lod.Cli -c Release -- "D:\Kiyafetler" "D:\LOD" --error-folder "D:\Hatalilar" --route VertexLimit=Output --route Limited=Errors
```

`--route` tekrar edilebilir; hedef `Output` veya `Errors` olur. Tür kodları:
`Format`, `Structure`, `VertexLimit`, `BufferMismatch`, `Indices`, `VertexData`, `Skin`,
`Unsupported`, `Merge`, `Reduction`, `Verification`, `FileAccess`, `ClothSkipped`,
`ExistingLods`, `Limited`, `Forced`, `Other`. Belirtilmeyen türler varsayılan kurallarını kullanır.

`--merge` birleştirmeyi açar; `--merge-distance` model birimi cinsindedir ve tek başına da merge seçeneğini açar.
`--hair` saç modunu, `--no-recursive` alt klasörleri kapatmayı seçer. `--force-target` açıkken
`--error` ve `--hair` uygulanmaz. CLI `Ctrl+C` ile durdurulur; devam eden native geometri işlemi
bitmeden iptal uygulanamaz. Kaynak dosyalar internete yüklenmez.

Altyapı: [CodeWalker](https://github.com/dexyfex/CodeWalker),
[meshoptimizer](https://github.com/zeux/meshoptimizer), [SharpDX](https://github.com/sharpdx/SharpDX),
[.NET/WPF](https://github.com/dotnet/wpf). grzyClothTool veya Sollumz'un resmi ürünü değildir.
