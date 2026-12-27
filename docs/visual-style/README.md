# Görsel stil: cartoon

Roadmap 5.1'in kararı. Şekiller cartoon, ışık ve malzeme zengin. Yer, su kenarında bir İtalyan lokantası.

| Gündüz | Gece |
| --- | --- |
| ![Gündüz](day.jpg) | ![Gece](night.jpg) |
| ![Gündüz yakın](day_close.jpg) | ![Gece yakın](night_close.jpg) |

Yukarıdan bakan gündüz kamerası:

![Oyun kamerası](day_game.jpg)

Resimler Unity'de, projenin render ayarlarıyla alındı. Bu resimlerdeki modeller deneme amaçlı, kaynağı `prototype/cartoon-look` branch'inde. Oyundaki karakterler `Assets/Art/Chef`, restoranlar ve yemekler `Assets/Art/Restaurant` ile `Assets/Art/Food` içinde. Restoran modellerinin kaynağı: [models](models/README.md).

## Şekil kuralları

- Köşeler yuvarlak, parçalar kalın ve tombul. İnce ve keskin parça yok.
- Kafa büyük, gövde küçük. Karakteri şapka, bıyık ve önlük tanıtır.
- Siyah kontur yok. Kenarı rim light ayırır.
- Desen iri tutulur, gündüz kamerasından seçilmeyen detay eklenmez.

## Efektler

| Efekt | Nerede |
| --- | --- |
| Procedural noise, normal map, roughness map | Bütün yüzeyler |
| Ambient occlusion | Bütün sahne |
| Soft directional shadows | Güneş ve ay |
| Subsurface scattering | Ten, yemek, yaprak, kumaş, mum |
| Planar reflection, water caustics | Su ve suya yakın yüzeyler |
| Fresnel rim light | Karakterler ve eşyalar |
| Volumetric fog | Gün ışığı ve fenerler |
| Emissive bloom | Fener, mum, fırın, gece pencereleri |
| ACES filmic tone mapping | Bütün görüntü |

![Efektler kapalı ve açık](effects.jpg)

## Hız

Ölçüm: Apple M5, 1920x1080, editör, 942 ayrı parça, Unity 6000.6.0f1. Bir karenin süresi, üç ölçümün en düşüğü ve en yükseği. 60 FPS için sınır 16,7 ms.

| Ayar | Gündüz | Gece |
| --- | --- | --- |
| Hepsi açık | 27-29 ms | 27-30 ms |
| Yansıma yarım boy | 20-27 ms | 23-29 ms |
| Yansıma ve fog kapalı | 13-15 ms | 14-21 ms |

**Bu hâliyle 60 FPS'e ulaşmıyor.** Oyuna takılırken (5.3) şunlar gerekir:

- Sabit parçalar birleştirilir, her karede 942 parça ayrı ayrı çizilmez.
- Yansıma yarım boy olur. Yansıma ve fog, ayarlar ekranından kapatılabilir.
- Fenerler gölge çizmez.
- Gündüz kamerasını kapatan pergola ve sarmaşık gündüz gizlenir.

### Oyunun kendisi

Yukarıdaki tablo deneme sahnesi. Oyunda yansıma ve fog yok, bir parça tek mesh ve fenerler gölge çizmez. Gerçek build, Apple M5, 1920x1080, vSync kapalı, HUD açık, 4 oyuncu. Eski ve yeni build art arda altışar kez, makine başka işlerle yüklüyken (load 4-35). Bir karenin süresi, altı turun ortancası (parantezde %95'i):

| Görüntü | Kalite | Önce | Şimdi |
| --- | --- | --- | --- |
| Gündüz kamerası | High | 4,1 ms (5,8) | 2,7 ms (4,1) |
| | Medium | 3,2 ms (4,4) | 2,0 ms (2,8) |
| | Low | 2,9 ms (3,8) | 1,5 ms (2,2) |
| Gece, meydan | High | 4,2 ms (4,8) | 2,6 ms (3,1) |
| | Medium | 3,1 ms (3,7) | 1,9 ms (2,6) |
| | Low | 2,4 ms (3,3) | 1,6 ms (2,3) |

Önceki ve şimdiki ortancaların aralığı hiçbir satırda çakışmıyor, %95 değerleri kaba. Diğer üç oyuncu ayrı client değil, server'ın koyduğu karakterler. Bütünleşik ekran kartlı bir laptop'ta ölçülmedi.

- Ambient occlusion geçişi yok: en pahalı tek işti ve modellere zaten işlenmiş olduğu için fark görünmüyor. Bir renderer özelliği kapalı bırakılmaz, silinir. Kapalı bırakılan ambient occlusion build'de görüntüyü bozdu.
- Kalite seviyeleri `Assets/Settings/{Low,Medium,PC}_RPAsset.asset`. Alttaki seviye hiçbir ayarda üsttekinden pahalı olmaz, `QualityLevelTests` bunu denetler.
- Ekran kartı bir görünümü ilk çizdiğinde hazırlar ve oyun o an durur. Gündüz gizli olan silah, atış ve para çantası bu yüzden sahne açılırken üç kare boyunca görünmeyecek kadar küçük çizilir: `FirstUseWarmUp.prefab`. Geceye ya da kavgaya yeni bir efekt eklenince prefab'ı oradaki listeye girer.

## Renkler

| Yer | Renk |
| --- | --- |
| Takım 1 | `#F03E3E` |
| Takım 2 | `#2F7BFF` |
| Karo, açık ve koyu | `#AC8058`, `#93583A`. Beyaz şef gündüz kamerasında karodan ayrılsın diye koyu |
| Duvar | `#FFC98A` |
| Ahşap kaplama | `#1FA6A0` |
| Ahşap | `#B5652F`, `#6B3420` |
| Çatı ve saksı | `#E5673A` |
| Pirinç | `#F7A23A` |
| Yaprak | `#2F9E4F` ile `#9BDB55` arası |
| Gökyüzü, gündüz | `#1787E8` ile `#A9E4FF` arası |
| Gökyüzü, gece | `#101546` ile `#7A4A9A` arası |
| Fener ışığı | `#FFB050` |

Takım renkleri birbirinden her görme türünde ayrılıyor (CIE76 farkı 122, kırmızı ve yeşili ya da maviyi ayıramayanlarda en az 95). Kırmızı takım koyu karoda (en az 17), mavi takım yeşil kaplamada (en az 19) zayıf kalabiliyor. Bu yüzden takım, renge ek olarak şapka veya önlük deseniyle de belli edilir.

## Ölçü kuralı

Sahnede bugün geçerli olan ölçülerden çıkarıldı. 1 Unity birimi 1 metredir.

| Parça | Ölçü | Bugün |
| --- | --- | --- |
| Oyuncu | 1,75 m boy, 0,6 m en | Aynı |
| Müşteri | 1,6 m boy, 0,6 m en | Aynı |
| Zemin karesi | 1 x 1 m, her şey bu ızgaraya oturur | Aynı |
| İstasyon ve malzeme kutusu | 1 x 1 m taban, 0,9 m tezgâh yüksekliği | 0,87 m |
| Masa | 1 x 1 m taban, 0,8 m yükseklik | 0,87 m, müşterinin eli buna göre |
| Sandalye | 0,5 x 0,5 m taban, oturma yüksekliği 0,45 m | 0,53 m, karakterin oturma animasyonu buna göre |
| Tezgâh üstü ve elde taşınan eşya | Gerçeğin yaklaşık 1,5 katı | Yemekler var |
| İki eşya arası yol | En az 1 m | Aynı |
| Kapı ve geçit | En az 1,5 m en, 2,4 m yükseklik | Yok |

İki kural:

1. **Gündüz kamerası 12 metre yukarıda.** Bir yemek veya malzeme oradan tanınmıyorsa detay eklenmez, büyütülür.
2. **Çarpışma ölçüsü modelden bağımsızdır.** Model değişince mutfağın oynanışı değişmez.

## Arayüz

- Renkler, yazı boyları ve bildirim süreleri `Assets/Data/Settings/HudStyle.asset` içinde. Yeni bir panel `HudStyled` ile oradan alır.
- Paneller ve simgeler `uv run tools/make_ui_sprites.py` ile üretilir, `Assets/Art/UI` altına yazılır.
- Açık krem panel seçim yapılan ekranlarda, koyu yarı saydam panel oyunun üstünde kullanılır.
- Hiçbir bilgi sadece renkle verilmez: takımın adı, canın sayısı, acele siparişin `!` işareti her zaman yazılıdır.
