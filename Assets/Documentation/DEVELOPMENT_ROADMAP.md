# Ristorante Rumble Yol Haritası

Bu dosya yapılacak işlerin **tek kaynağıdır**. İşler tarihe göre değil, sıraya ve bitiş kriterine göre ilerler. Oyun kuralları [GDD](../PROJECT_ARCHITECTURE.md)'de, teknik kararlar [teknik kılavuzda](../TECH_ARCHITECTURE.md), branch ve build akışı `docs/CI.md`'dedir.

## Hedef

**Ücretsiz bir demo:** Bir arkadaş grubu lobi kurar, iki takım gündüz restoran işletir, gece birbirini soyar ve maç bir kazananla biter.

Oyunun sorusu şu: *Gündüz kazandığın para geceyi, gece çaldığın para ertesi günü değiştiriyor mu?* Bu bağı güçlendirmeyen iş demoya girmez.

| Demoda var | Demodan sonra |
| --- | --- |
| Sipariş, servis ve para | Sahte müşteri |
| Malzeme stoku ve basit dükkân | Oyuncu sınıfları |
| Tek silahlı gece savaşı | İzleyici modu |
| Kasa soygunu | Restoranı serbest yerleştirme |
| İtibar, kazanma koşulu, maç sonu | Upgrade ağacı |
| Tek görsel stil, temel ses, kısa yönlendirme | Ek silahlar, tekrar bağlanma, host değişimi |

## Neredeyiz

**Sıradaki adım birlikte oynamak.** Aşama 1-4'ün kodu ve Aşama 5'in ilk hâli yazıldı, ama hiçbir aşamanın kapısı henüz geçilmedi: kapılar oyunun gerçekten oynanmasını istiyor.

| Aşama | Sonunda elimizde ne olur | Durum |
| --- | --- | --- |
| 0. Temel | Lobiden başlayan, test edilen bir proje | 🎮 Son deneme kaldı |
| 1. Tam gündüz | Para kazandıran bir gündüz | 🎮 Kod `dev`'de, ayar kaldı |
| 2. Gece prototipi | "Gece eğlenceli mi?" sorusunun cevabı | 🔶 Kod PR #52'de, cevap oyun testinde |
| 3. Tam round | Gündüz ve gecenin birbirini beslediği bir round | 🔶 Kod PR #52'de |
| 4. Tam maç | Başı ve sonu olan bir maç, bütün demo özellikleri | 🔶 Kod PR #52'de, denge kaldı |
| 5. Görünüş ve his | Küplerden çıkmış, anlaşılır bir oyun | 🔶 İlk hâli PR #52'de |
| 6. Demo yayını | Herkesin indirebildiği demo | ⬜ Oyun testinden sonra |

| İşlerin durumu | Sayı | İşler |
| --- | --- | --- |
| ✅ `dev`'de | 8 | 1.1-1.7, 5.1 |
| 🔶 PR #52'de, onay bekliyor | 23 | 2.1-2.4, 3.1-3.6, 4.1-4.5, 5.2-5.9 |
| 🎮 Birlikte oynayınca biter | 4 | 0.1, 1.8, 2.5, 4.6 |
| ⬜ Başlamadı | 5 | 6.1-6.5 |

**Kapıların istisnası:** Oyun testine vakit bulunamadığı için sonraki aşamaların işleri kapılar beklenmeden yazıldı. Kapılar geçerliliğini koruyor. Oyun testinde çalışmayan bir parça çıkarsa, üstüne kurulan işlerden önce o düzeltilir.

## Çalışma kuralları

1. **Aşama kapısı.** Bir aşama, kapısındaki bütün maddeler sağlanınca biter. Sonraki aşamanın işi ondan önce başlamaz. İstisnalar "erken başlayabilir" diye yazılıdır.
2. **Kişi başı tek iş.** Yeni işe geçmeden önceki iş merge edilir.
3. **Yukarıdan aşağıya.** Numara, yapılma sırasıdır. Aynı anda yürüyebilecek işler "Bekler" sütunundan anlaşılır.
4. **Önce çalışsın, sonra güzelleşsin.** Aşama 5'e kadar küp ve basit arayüz yeterlidir.
5. **Yeni fikir doğrudan plana girmez.** Önce [demodan sonra](#demodan-sonra) listesine yazılır. Demoya girecekse eşit büyüklükte bir iş çıkar.
6. **Hata önceliği.** Oyunu durduran veya ilerlemeyi bozan hata, yeni özellikten önce çözülür. Diğerleri aşama kapısından önce ele alınır.

**Bir iş ne zaman hazırdır:** Kabul kriteri yazılı, beklediği işler bitmiş ve gereken tasarım kararı verilmiş.

**Bir iş ne zaman biter:**

- Kabul kriteri, host ve en az bir client ile denendi.
- Kurallara sunucu karar veriyor, client sadece istek gönderiyor.
- Ayarlanacak sayılar kodda değil, ScriptableObject'te.
- Kural içeren işin otomatik testi var, CI yeşil.
- Diğer geliştirici onayladı, PR `dev`'e girdi.
- Tasarım değiştiyse GDD aynı PR'da güncellendi.

## Aşama 0: Temel

Bitti: lobi ve Relay altyapısı, takım, faz döngüsü, pişirme zinciri, sunucu kuralları, host çıkınca menüye dönüş, CI, otomatik testler, `dev → test` build'i.

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 0.1 | İki bilgisayarda gerçek oturum | İkisi | - | Farklı ağlardaki iki kişi lobiden girer, farklı takımlarda pişirir, bir gün ve gece geçer. Host çıkınca diğeri mesajla menüye döner |

**Kapı:** 0.1 sorunsuz tamamlandı. Çıkan bağlantı hataları kapatıldı.

## Aşama 1: Tam gündüz

Müşteri gelir, sipariş verir, oyuncu pişirip servis eder, takım para kazanır.

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 1.1 | Sipariş sözleşmesi | Tuna | - | Mevcut `OrderData` müşteriye ve restorana bağlanır. Sipariş oluşturma, teslim ve iptal olayları tanımlı. Sabır her karede ağdan gönderilmez |
| 1.2 | Müşteriler ana sahnede | Tuna | - | `Game.unity`'de iki restoranın da koltukları ve yürüme alanı var. Müşteri sadece gündüz gelir, gün bitince kalkar |
| 1.3 | Sipariş verme ve sabır | Tuna | 1.1, 1.2 | Oturan müşteri rastgele tarif ister. Sabrı biterse ödemeden gider ve koltuk boşalır |
| 1.4 | Tezgâhtan alıp masaya servis | Alperen | 1.1 | Yemek tezgâhtan alınır, doğru siparişe verilir. Yanlış yemek kabul edilmez. Tezgâh dolup kilitlenmez |
| 1.5 | Ödeme | Alperen | 1.3, 1.4 | Doğru servis, tarifin fiyatını sadece o takıma bir kez ekler |
| 1.6 | Sabit gündüz kamerası | Alperen | 1.2 | Her oyuncu kendi restoranının tamamını, bütün masaları ve istasyonları aynı anda görür. Gece kamerasına geçiş bozulmaz |
| 1.7 | Sipariş balonu ve HUD | Alperen | 1.3 | Oyuncu kimin ne istediğini ve ne kadar beklediğini iki ekranda da görür. Bilgi sadece renkle anlatılmaz |
| 1.8 | Gündüz ayarı | İkisi | 1.5, 1.6, 1.7 | Müşteri sayısı, sabır, pişme, yanma süresi ve tezgâh kapasitesi kapıdaki hedefe göre ayarlandı |

1.1 bitince Tuna 1.3'e, Alperen 1.4'e geçer ve paralel çalışırlar.

**Erken başlayabilir:** 5.1 (görsel stil kararı). Kod işini bekletmez, Aşama 2 sonuna kadar yeterlidir.

**Kapı:**

- 4 oyuncu, 120 saniyelik bir günde takım başına en az 3 sipariş tamamlıyor.
- Oyunu ilk kez gören biri, sözlü yardım almadan ilk siparişini servis edebiliyor.
- Üst üste 3 gün oynandığında sipariş, koltuk veya tezgâh takılı kalmıyor.

## Aşama 2: Gece prototipi

Amaç bitmiş bir sistem değil, bir cevap. Küplerle, tek haritada, gerekirse atılacak kodla yapılır.

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 2.1 | Gece kontrolü ve kamerası | Alperen | Aşama 1 | Omuz üstü kamera, fareyle bakış, kameraya göre hareket. Gündüz ve gece kontrolleri birbirine karışmaz |
| 2.2 | Tek tabanca, can ve ölüm | Tuna | Aşama 1 | Anında isabet eden atış. İsabete ve hasara sunucu karar verir. Takım arkadaşı hasar almaz |
| 2.3 | Yeniden doğma | Tuna | 2.2 | Ölen oyuncu bekleyip kendi tarafında doğar |
| 2.4 | Prototip kasa | Alperen | 2.1 | Rakip restorandan para alıp kendi tarafına taşımak mümkün |
| 2.5 | Gece oyun testi | İkisi | 2.3, 2.4 | En az 4 kişi, en az 5 gece oynar. Gözlemler yazılır |

**Kapı, üç sonuçtan biri seçilir:**

- **Devam:** Oyuncular kendiliğinden bir gece daha istiyor. Aşama 3'e geçilir.
- **Değiştir:** Fikir iyi ama bir parça çalışmıyor. O parça değiştirilir ve 2.5 bir kez tekrarlanır.
- **Vazgeç:** İki denemede de eğlenceli değil. Silahlı savaş yerine sadece gizlice çalma ve kovalama denenir, GDD güncellenir.

Bu karar verilmeden silah modeli, gece haritası veya dükkân yapılmaz.

## Aşama 3: Tam round

Prototipte işe yarayan parçalar kalıcı hâle gelir ve iki faz paraya bağlanır.

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 3.1 | Savaşın kalıcı hâli | Tuna | Aşama 2 | Atış hızı, menzil ve faz sunucuda denetlenir. Hile denemeleri otomatik testte reddedilir |
| 3.2 | Takım kasası | Alperen | Aşama 2 | Takımın parası kasada durur. Çalınabilecek pay sınırlıdır, takım tek gecede sıfırlanmaz |
| 3.3 | Soygun ve düşen para | Alperen | 3.1, 3.2 | Çalan taşır, ölünce düşürür, para geri alınabilir. Toplam para kendiliğinden artmaz veya kaybolmaz |
| 3.4 | Gece haritası, küplerle | Alperen | 3.1 | İki tarafa eşit mesafe, siper ve en az iki giriş yolu |
| 3.5 | Gece arayüzü | Alperen | 3.1 | Nişangâh, can, isabet bildirimi, taşınan para |
| 3.6 | Faz geçişi | Tuna | 3.3 | Elde yemek, para veya açık menü varken faz değişince hiçbir şey takılı kalmaz |

**Kapı:**

- 4 oyuncu üç round'u kesintisiz bitiriyor.
- Gecelerin çoğunda en az bir soygun deneniyor, savunma da bazen kazanıyor.
- Oyuncular gündüz kazandıkları paranın geceyi etkilediğini kendileri söylüyor.

## Aşama 4: Tam maç

Bu aşamanın sonunda **demo özellikleri tamamdır**. Sonrasında yeni özellik eklenmez.

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 4.1 | Takım malzeme stoku | Tuna | Aşama 3 | Pişirmek tarifteki malzemeyi takım stokundan düşer. Stok yoksa pişmez ve sebebi görünür. Malzeme istasyona elle taşınır |
| 4.2 | Basit dükkân | Alperen | 4.1 | Malzeme ve bir geceliğine geçerli güçlendirme satılır. Yetersiz para ve aynı anda alım sunucuda doğru işlenir |
| 4.3 | İtibar | Tuna | Aşama 3 | Servis, kaçan müşteri, öldürme ve ölme itibarı GDD'deki yönde değiştirir. İki takımın toplamı hep %100 |
| 4.4 | Kazanma ve maç sonu | Tuna | 4.3 | %70'e ulaşınca son süre başlar. Rakip toparlanamazsa maç biter, sonuç ekranı gelir, lobiye dönülür |
| 4.5 | Kopan oyuncu | Alperen | 4.4 | Biri düşünce maç sürer, elindeki para ve yemek kaybolmaz. Takım boş kalırsa maç düzgün biter |
| 4.6 | Maç ayarı | İkisi | 4.2, 4.4 | Tarifler, fiyatlar, itibar ve süreler tam maçlarla ayarlandı |

**Kapı:**

- 6 kişi üç tam maçı, geliştirici müdahalesi olmadan bitiriyor.
- Hiçbir takım sadece gündüzü veya sadece geceyi oynayarak sürekli kazanmıyor.
- İki tarif de tercih ediliyor.
- Oyunu durduran bilinen hata yok.

## Aşama 5: Görünüş ve his

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 5.1 | Görsel stil kararı | Alperen | - | Tek köşelik örnek sahne, renk paleti ve ölçü kuralı onaylandı. Karar: cartoon, `docs/visual-style` |
| 5.2 | Hazır asset listesi | Alperen | 5.1 | Her model ve ses için "yap" veya "hazır al" kararı. Lisansları demo ve public repo için uygun |
| 5.3 | Restoran ve mutfak | Alperen | 5.2, Aşama 4 | Küpler kalkar. Her istasyon uzaktan ayırt edilir. Seçilen stil hedef bilgisayarda 60 FPS çalışır |
| 5.4 | Müşteri, yemek ve silah | Alperen | 5.3 | Yemekler gündüz kamerasından tanınır. Takımlar gece ayırt edilir |
| 5.5 | Gece haritası | Alperen | 5.3 | Siperler ve yollar Aşama 3'teki ölçüleri korur |
| 5.6 | Ses altyapısı ve sesler | Tuna | 5.2 | Pişme, servis, para, atış, faz geçişi ve ayak sesi. Üç müzik: menü, gündüz, gece. Yapıldı, sesler `tools/make_sounds.py` ile üretildi; kulakla dinleyip ses seviyelerini ayarlamak kaldı |
| 5.7 | Arayüzün son hâli | Alperen | 5.1 | Bütün ekranlar aynı stilde. Hatalar oyuncuya anlaşılır mesajla görünür |
| 5.8 | Ayarlar ekranı | Tuna | 5.7 | Ses, görüntü ve fare hassasiyeti kaydedilir. Yapıldı, görünüşü 5.7'de |
| 5.9 | İlk oyun yönlendirmesi | Tuna | 5.7 | Kısa, yerinde ipuçları. Ayrı bir eğitim bölümü yok. Yapıldı, görünüşü 5.7'de |

**Kapı:**

- Oyunu ilk kez gören 4 kişi, yardım almadan bir maç bitiriyor.
- Bir ekran görüntüsünden oyunun ne olduğu anlaşılıyor.
- 10 oyunculu denemede hedef bilgisayarda akıcı çalışıyor. Hedef bilgisayar bu aşamanın başında yazılır.

## Aşama 6: Demo yayını

Sadece hata düzeltme, ayar ve yayın hazırlığı.

| # | İş | Kim | Bekler | Kabul kriteri |
| --- | --- | --- | --- | --- |
| 6.1 | Kapalı test | İkisi | Aşama 5 | En az 8 kişi `test` build'iyle oynar, geri bildirim toplanır |
| 6.2 | Hata ve ayar turu | İkisi | 6.1 | Oyunu durduran ve sık görülen hatalar kapandı |
| 6.3 | itch.io sayfası | Alperen | 6.1 | Açıklama, görseller, kısa video, gereksinimler, asset ve font künyesi |
| 6.4 | Yayın provası | Tuna | 6.2 | Hotfix, geri alma ve backsync denendi |
| 6.5 | Yayın | İkisi | 6.3, 6.4 | İlk `test → prod` geçişi, GitHub Release ve itch.io |

**Kapı:** Yayın build'ini indiren iki yabancı, birlikte bir maç bitirebiliyor.

`prod`'a bu aşamadan önce hiçbir şey alınmaz.

## Verilmesi gereken kararlar

Her karar, yanındaki iş başlamadan verilir ve GDD'ye yazılır.

| Karar | İlk ihtiyaç | Öneri |
| --- | --- | --- |
| Müşteri restoranı nasıl seçer? | 1.2 | Şimdilik eşit şans. İtibar gelince itibara göre |
| Yanlış yemek verilince ne olur? | 1.4 | Kabul edilmez, yemek elde kalır |
| Yemek tezgâha uğramadan servis edilebilir mi? | 1.4 | Evet, tezgâh bekletme alanıdır |
| Öldükten sonra bekleme süresi | 2.3 | 4 saniye. 2.5'te ayarlanır |
| Bir gecede çalınabilecek en fazla pay | 3.2 | Kasanın küçük bir yüzdesi. GDD'deki "servis edilen yemek değerine bağlı" kuralı denendikten sonra eklenir |
| Çalan oyuncu yavaşlar mı? | 3.3 | Evet, savunmaya şans verir |
| İtibar değişim miktarları | 4.3 | Servis +3, kaçan müşteri -2, öldürme +1, ölme -1. İlk denge geçişinde değişmedi |
| %70'ten sonraki son sürenin uzunluğu | 4.4 | Bir tam round |

## Riskler

| Risk | Neden önemli | Ne yapıyoruz | Ne zaman kapanır |
| --- | --- | --- | --- |
| Gece eğlenceli çıkmaz | Oyunun yarısı | Her şeyden önce ucuz prototip | Aşama 2 |
| Kapsam büyür | Ekip iki kişi | Demo listesi ve "gireni çıkar" kuralı | Aşama 4 |
| Görsel işler Alperen'de birikir | Tek kişi tasarım, 3D ve kod yapıyor | Erken stil kararı, hazır asset, 5. aşamada kod işleri Tuna'da | Aşama 5 |
| Gerçek ağda sorun çıkar | Bugüne kadar sadece yerel denendi | 0.1 ve her aşama sonunda iki bilgisayarlı deneme | Her kapı |
| 10 oyuncuda yavaşlar | Müşteri, mermi ve oyuncu aynı anda | Aşama 4'te 6 kişi, Aşama 5'te 10 kişi | Aşama 5 |
| Oyun testine kişi bulunamaz | Kapılar 4, 6 ve 8 kişi istiyor | Aşama 1 sürerken sabit bir test grubu kurmak | Aşama 1 |

**Bilinen denge sorunu:** Pizza 3, burger 2 malzeme istiyor ama pizzanın malzemeleri fırına yakın. Yani pizza bir sefer fazla, yol olarak daha kısa. Bir oyuncunun bir yemek için harcadığı iş (sahnedeki yerlerden hesap; oyuncu her noktanın 1,2 m yanında durur, 5 m/sn yürür, her E 0,6 sn sayılır):

| | Malzeme yolu | Servis yolu | E | İş | Fiyat - malzeme | İş saniyesi başına |
| --- | --- | --- | --- | --- | --- | --- |
| Pizza | 8,8 m | 7,1 m | 8 | 8,0 sn | 105 - 30 = 75 | 9,4 |
| Burger | 18,8 m | 6,6 m | 6 | 8,7 sn | 100 - 20 = 80 | 9,2 |

Pizza bu yüzden 100'den 105'e çıktı, pişme süreleri 5 saniyede kaldı. Bu bir öneridir: oyuncu daha uzaktan basarsa pizza öne geçer (2 m'de 12,5'e 11,8), koşarsa burger (11,0'a 11,8). Taşıma kapalıyken burger sipariş başına 5 fazla bırakır. Müşteri rastgele istediği için fiyat, seçimden çok geliri etkiler. 4.6'da gerçek maçlarla ayarlanacak.

**İlk denge geçişi (4.6, hesap):** Sayılar bot verisine göre ayarlanmış küçük bir modelden geliyor, gerçek maçta denenmedi. Restoran ve gün başına:

| | 1'e 1 | 2'ye 2 | 3'e 3 | 5'e 5 |
| --- | --- | --- | --- | --- |
| Müşteri aralığı / sınırı | 4 sn / 8 | 2,9 sn / 10 | 2,2 sn / 13 | 1,5 sn / 18 |
| Sabır | 45 sn | 41 sn | 37 sn | 29 sn |
| Servis, önce → sonra | 9,6 → 9,2 | 11,2 → 13,2 | 11,3 → 16,0 | 11,3 → 16,8 |
| Malzemeden sonra kalan | $710 | $1020 | $1240 | $1300 |
| 2. günden sonra gerideki takım kazanır, önce → sonra | %21 → %23 | %13 → %22 | %13 → %28 | |

- Son satır eşit güçte iki takım içindir. İki masayla bu oranlar %27, %26 ve %31'di: üçüncü masa boş yer açtığı için müşteri yine önde olana gidiyordu. Bu yüzden `reputationPull` 0,5'ten 0,25'e indi.
- İki güçlendirme $270 yerine $1100: bir günün geliri birine yeter, ikisine zor yeter.
- Her restoranda üç masa, altı sandalye var. 4'e 4'ten sonra servis artmaz, çünkü tek fırın ve tek ızgara sınır olur (yaklaşık 17 servis).

## Teknik borç

Oyunu durdurmaz. İlgili dosyaya dokunulduğunda yapılır.

- Müşteri sahnesinin yürüme alanı (NavMesh) kaymış bir noktada duruyor. 1.2'de `Game.unity` için yeniden hazırlanır.
- Karakter dokuları repo boyutunun yaklaşık dörtte üçü. 5.4'te küçültülür.

## Demodan sonra

Sıra, demodan gelen geri bildirimle belirlenir: sahte müşteri, oyuncu sınıfları, ek silahlar, upgrade ağacı, restoran yerleştirme, izleyici modu, tekrar bağlanma, host değişimi, rastgele olaylar.
