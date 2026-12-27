# Restoran modelleri

Oyundaki istasyonlar, eşyalar, yemekler ve zemin bu script'lerden çıkar. Blender dosyası yok, kaynak koddur.

```sh
Blender -b --factory-startup -P docs/visual-style/models/build.py              # hepsi
Blender -b --factory-startup -P docs/visual-style/models/build.py -- Oven Pizza  # seçilenler
```

`--pictures klasör` eklenirse her parçanın iki resmi de çıkar. Script `Assets/Art/Restaurant` ve `Assets/Art/Food` içindeki FBX'lerin ve iki dokunun üstüne yazar.

| Dosya | İçinde ne var |
| --- | --- |
| `pieces.py` | Parçaların şekli ve ölçüsü |
| `palette.py` | Renkler ve yüzeyler. Bütün parçalar tek dokuyu paylaşır |
| `textures.py` | Palet ve sıva, ahşap, dokuma deseni |
| `kit.py` | Yuvarlak kutu, tornalanmış şekil, boru gibi yapı taşları |

## Kurallar

- Ölçüler Unity eksenlerinde ve metre. Ön taraf `-z`, gündüz kamerası oradan bakar.
- Tezgâh, istasyon ve masa üstü 0,87 m, oturma yeri 0,53 m. Animasyonlar bu yükseklikleri kullanır.
- Tabak çapı 0,54 m, elde taşıma pozu buna göre.
- Çiğ malzeme ahşap tahtada, pişmiş yemek beyaz tabakta durur.
- Her parça tek mesh ve tek malzeme. Takım rengi malzemeden gelir: `PropsTeamA`, `PropsTeamB`.
- İlk uv'nin x'i palet sütunu, y'si modele işlenmiş ambient occlusion. İkinci uv desenin yeri.
