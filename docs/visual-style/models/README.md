# Oyunun modelleri

Restoranlar, yemekler ve gece haritası bu script'lerden çıkar. Blender dosyası yok, kaynak koddur.

```sh
Blender -b --factory-startup -P docs/visual-style/models/build.py              # hepsi
Blender -b --factory-startup -P docs/visual-style/models/build.py -- Oven Pizza  # seçilenler
```

`--pictures klasör` eklenirse her parçanın iki resmi de çıkar. Script `Assets/Art/Restaurant`, `Assets/Art/Food` ve `Assets/Art/Arena` içindeki FBX'lerin ve iki dokunun üstüne yazar.

| Dosya | İçinde ne var |
| --- | --- |
| `pieces.py` | Parçaların şekli ve ölçüsü |
| `arena.py` | Gece haritasındaki blokların modelleri ve sokak taşı. Ölçüleri `NightArenaLayout.asset`'ten okur |
| `palette.py` | Renkler ve yüzeyler. Bütün parçalar tek dokuyu paylaşır |
| `textures.py` | Palet ve sıva, ahşap, dokuma deseni |
| `kit.py` | Yuvarlak kutu, tornalanmış şekil, boru gibi yapı taşları |

## Kurallar

- Ölçüler Unity eksenlerinde ve metre. Ön taraf `-z`, gündüz kamerası oradan bakar.
- Tezgâh, istasyon ve masa üstü 0,87 m, oturma yeri 0,53 m. Animasyonlar bu yükseklikleri kullanır.
- Tabak çapı 0,54 m, elde taşıma pozu buna göre.
- Çiğ malzeme ahşap tahtada, pişmiş yemek beyaz tabakta durur.
- Her parça tek mesh ve tek malzeme. Takım rengi malzemeden gelir: `PropsTeamA`, `PropsTeamB`, ortadaki parçalarda `PropsNeutral`.
- Haritada bir bloğun ölçüsü değişince önce `build.py`, sonra Tools > Night Arena > Build Prefab çalışır. Modeli olmayan blok küp olarak kalır. Çarpışma her zaman küpten gelir.
- Görünmeyen yüzler (başka bir şeklin içinde, yerin altında ya da bel hizasının altında aşağı bakanlar) modele girmez, `kit.py` bunları kendisi siler. Alttan görünen bir parça `ground=False` ile yapılır.
- İlk uv'nin x'i palet sütunu, y'si modele işlenmiş ambient occlusion. İkinci uv desenin yeri.
