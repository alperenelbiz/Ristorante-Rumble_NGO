# Görsel stil seçenekleri

Roadmap 5.1 için üç renk paleti ve bir ölçü önerisi. **Henüz karar değil.** Biri seçilince diğer ikisi bu klasörden silinir.

Yön zaten belli: stilize low-poly. Buradaki resimler Unity küpleri ve küreleriyle yapıldı, model kalitesini değil renk ve ışığı gösterir. Üç örnekte de aynı köşe ve aynı ışık açısı var.

## Palet A: Trattoria

Sıcak, tanıdık İtalyan lokantası.

| Gündüz | Gece |
| --- | --- |
| ![A gündüz](A_trattoria_day.jpg) | ![A gece](A_trattoria_night.jpg) |

## Palet B: Noir

Koyu bordo ve pirinç. Mafya filmi havası, geceye en yakın olan.

| Gündüz | Gece |
| --- | --- |
| ![B gündüz](B_noir_day.jpg) | ![B gece](B_noir_night.jpg) |

## Palet C: Pop

Parlak, oyuncak gibi. Parti oyunu olduğu ilk bakışta anlaşılır.

| Gündüz | Gece |
| --- | --- |
| ![C gündüz](C_pop_day.jpg) | ![C gece](C_pop_night.jpg) |

## Renkler

| Parça | A | B | C |
| --- | --- | --- | --- |
| Takım 1 | `#D6453A` | `#C22F42` | `#FF5A5F` |
| Takım 2 | `#1F6FA8` | `#3A82C4` | `#3D7BFF` |
| Zemin, açık | `#E9D3B0` | `#EFE7D6` | `#FFE8B8` |
| Zemin, koyu | `#DDAE86` | `#2B2A2E` | `#FFC65C` |
| Duvar | `#F4E4C8` | `#5B1F2A` | `#4FC3C7` |
| Pervaz | `#7A8B4F` | `#C39A4A` | `#FFFFFF` |
| Ahşap | `#9A5B34` | `#4A2C22` | `#E08A4C` |
| Metal | `#C9A24B` | `#C39A4A` | `#7E6BD9` |
| Bitki | `#6E8F3E` | `#2F5A46` | `#57C46B` |
| Gece ortam ışığı | `#2A2B45` | `#1B1A30` | `#352C6B` |
| Lamba | `#FFB45E` | `#FFA24A` | `#FF9DE2` |

## Takımlar ayırt ediliyor mu?

İki rengin birbirinden ne kadar farklı göründüğü (CIE76 renk farkı, büyük olan iyi). Kırmızı ve yeşili ayıramayan oyuncular için de hesaplandı.

| Karşılaştırma | A | B | C |
| --- | --- | --- | --- |
| Takım 1 ile Takım 2 | 96, en kötü 61 | 89, en kötü 54 | 110, en kötü 85 |
| Takım 1 ile koyu zemin | 52, en kötü 26 | 69, en kötü 23 | 64, en kötü 29 |
| Takım 2 ile koyu zemin | 72, en kötü 64 | 52, en kötü 52 | 135, en kötü 129 |
| Takım 1 ile açık zemin | 67, en kötü 39 | 77, en kötü 49 | 70, en kötü 30 |
| Takım 2 ile açık zemin | 70, en kötü 65 | 64, en kötü 59 | 108, en kötü 99 |

Takım rengi üç palette de her görme türünde ayrılıyor. En zayıf nokta kırmızı takımın koyu zemindeki hâli. Bu yüzden hangi palet seçilirse seçilsin takım, renge ek olarak bir işaretle de belli edilmeli (örneğin şapka veya önlük deseni).

## Ölçü önerisi

Sahnede bugün geçerli olan ölçülerden çıkarıldı. 1 Unity birimi 1 metredir.

| Parça | Ölçü | Bugün |
| --- | --- | --- |
| Oyuncu | 1,75 m boy, 0,6 m en | Aynı |
| Müşteri | 1,6 m boy, 0,6 m en | Aynı |
| Zemin karesi | 1 x 1 m, her şey bu ızgaraya oturur | Kare yok |
| İstasyon ve malzeme kutusu | 1 x 1 m taban, 0,9 m tezgâh yüksekliği | 0,8 m küp, yarısı zeminin altında |
| Masa | 1 x 1 m taban, 0,8 m yükseklik | Aynı |
| Sandalye | 0,5 x 0,5 m taban, oturma yüksekliği 0,45 m | 0,4 m küp |
| Tezgâh üstü ve elde taşınan eşya | Gerçeğin yaklaşık 1,5 katı | Yok |
| İki eşya arası yol | En az 1 m | Aynı |
| Kapı ve geçit | En az 1,5 m en, 2,4 m yükseklik | Yok |

İki kural:

1. **Gündüz kamerası 12 metre yukarıda.** Bir yemek veya malzeme oradan tanınmıyorsa detay eklenmez, büyütülür.
2. **Çarpışma ölçüsü modelden bağımsızdır.** Model değişince mutfağın oynanışı değişmez.

## Karar için

- [ ] Palet seçildi
- [ ] Ölçü tablosu uygun
- [ ] Seçilen palet roadmap 5.1'e yazıldı
