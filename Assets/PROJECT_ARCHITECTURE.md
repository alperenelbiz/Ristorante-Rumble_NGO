# Ristorante Rumble - Proje Mimarisi

> Son Güncelleme: 29 Aralık 2026

**İşaretler:** ✅ kodda var · 🔶 kısmen var · ⬜ hedef tasarım, henüz yazılmadı · **Demodan sonra** ilk demoda yer almaz. ⬜ satırlarındaki sınıf, dosya ve prefab adları öneridir. İşaretsiz oyun kuralları tasarımı anlatır, kodda olduklarını göstermez. Aşama numaraları [yol haritasındaki](Documentation/DEVELOPMENT_ROADMAP.md) aşamalardır.

## 1. Oyun Genel Bakış

**Ristorante Rumble**, gündüz restoran yönetimi ve gece soygun/PvP savaşı içeren **5v5 rekabetçi multiplayer** bir oyundur.

### Temel Döngü

Gündüz ve gece sırayla döner. Pişirme, servis, alışveriş, PvP ve soygun kodda var ✅. Upgrade demodan sonradır.

```
┌─────────────────────────────────────────────────────────┐
│                    OYUN DÖNGÜSÜ                         │
├─────────────────────────────────────────────────────────┤
│                                                         │
│   ┌─────────────┐              ┌─────────────┐          │
│   │  GÜNDÜZ     │              │   GECE      │          │
│   │  FAZI       │ ──────────►  │   FAZI      │          │
│   │             │              │             │          │
│   │ • Yemek     │              │ • PvP       │          │
│   │ • Alışveriş │              │ • Soygun    │          │
│   │ • Upgrade   │              │ • Hırsızlık │          │
│   └─────────────┘              └─────────────┘          │
│         ▲                            │                  │
│         └────────────────────────────┘                  │
│                                                         │
└─────────────────────────────────────────────────────────┘
```

### Kazanma Koşulu
✅ Kurallar ve sonuç ekranı çalışıyor. Sayılar `MatchSettings` asset'inde.

- Başlangıç: Her takım **%50 itibar** ile başlar
- Hedef: İtibar oranını **%70-%30** seviyesine getirmek
- Bir takım %70'e ulaşınca rakibin son şansı başlar: o round'un kalanı ve bir sonraki round'un tamamı
- Rakip bu sürede onu %65'in altına çekerse son şans iptal olur, çekemezse maç biter. %65-%70 arasında gidip gelmek son şansı bitirmez, süresini de değiştirmez
- 7 round sonunda maç her durumda biter: önce itibar, eşitse para, o da eşitse berabere
- Bir takımdaki herkes çıkarsa 20 saniye sonra diğer takım kazanır
- Maçtan 10 saniye sonra herkes aynı lobi odasına döner, yeni maç aynı odadan başlar. Maçtan erken çıkan ana menüye döner
- İlk günden önce bir takım boşalırsa ve diğerinde en az iki kişi varsa, son katılanlar karşıya geçer ve takımlar arasında en fazla bir kişi fark kalır. İlk günün ilk 15 saniyesinde bir takım tamamen boşalırsa henüz hiç yemek servis edilmediyse ve en az iki kişi kaldıysa maç yeniden beklemeye döner, aynı kural geçerlidir. Tek kişi kaldıysa 20 saniye kuralı işler. Daha sonra kimse takım değiştirmez

---

## 2. Sistem Mimarisi

### 2.1 Core Systems (Çekirdek Sistemler)

```
┌──────────────────────────────────────────────────────────────────┐
│                           CORE SYSTEMS                           │
├──────────────────────────────────────────────────────────────────┤
│                                                                  │
│  ┌──────────────────┐ ┌──────────────────┐ ┌──────────────────┐  │
│  │ GameManager      │ │ SceneController  │ │ NetworkManager   │  │
│  │ ✅ implemente    │ │ ✅ implemente    │ │ ✅ implemente    │  │
│  │ • Oyun state     │ │ • Sahne geçişi   │ │ • NGO            │  │
│  │ • Faz timer      │ │ • DDOL           │ │ • Unity Transport│  │
│  │ • Round sayacı   │ │ • Menüye dönüş   │ │ • Relay          │  │
│  └──────────────────┘ └──────────────────┘ └──────────────────┘  │
│                                                                  │
│  ┌──────────────────┐ ┌──────────────────┐ ┌──────────────────┐  │
│  │ TeamManager      │ │ CameraManager    │ │ LightingManager  │  │
│  │ ✅ implemente    │ │ ✅ implemente    │ │ ✅ implemente    │  │
│  │ • Takım ataması  │ │ • Cinemachine    │ │ • Day/night      │  │
│  │ • 5v5            │ │ • Priority swap  │ │   light lerp     │  │
│  └──────────────────┘ └──────────────────┘ └──────────────────┘  │
│                                                                  │
│  ┌──────────────────┐ ┌──────────────────┐ ┌──────────────────┐  │
│  │ GameEvents       │ │ ReputationMgr    │ │ EconomyManager   │  │
│  │ ✅ implemente    │ │ ✅ implemente    │ │ ✅ implemente    │  │
│  │ • Static         │ │ • İtibar         │ │ • Takım parası ✅│  │
│  │   event bus      │ │   hesaplama      │ │ • Kazanç ✅      │  │
│  │ • GameState      │ │ • Kazanma        │ │ • Kasa ✅        │  │
│  └──────────────────┘ └──────────────────┘ └──────────────────┘  │
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

- `EconomyManager` takım parasını tutar ve senkronlar. Teslim edilen sipariş, tarifin fiyatını takıma ekler; maç sonu ekranı için bu kazanç ayrıca sayılır. Dükkan para harcatır.
- Lobi `LobbyManager`, Relay bağlantısı `RelayManager` içindedir. İkisi de ✅.

### 2.2 Day Phase Systems (Gündüz Fazı Sistemleri)

```
┌──────────────────────────────────────────────────────────────────┐
│                        DAY PHASE SYSTEMS                         │
├──────────────────────────────────────────────────────────────────┤
│                                                                  │
│  ┌─────────────────────────┐  ┌─────────────────────────┐        │
│  │ Mutfak                  │  │ Müşteriler              │        │
│  │ 🔶 kısmen               │  │ 🔶 prototip             │        │
│  │ • Pişirme ✅            │  │ • Müşteri spawn ✅      │        │
│  │ • Malzeme alma ✅       │  │ • Koltuk ✅             │        │
│  │ • İstasyonlar ✅        │  │ • Sipariş ✅            │        │
│  │ • Tarifler ✅           │  │ • Sabır süresi ✅       │        │
│  │ • Malzeme tüketimi ✅   │  │ • Sahte müşteri: sonra  │        │
│  └─────────────────────────┘  └─────────────────────────┘        │
│                                                                  │
│  ┌─────────────────────────┐  ┌─────────────────────────┐        │
│  │ ShopManager             │  │ UpgradeManager          │        │
│  │ ✅                      │  │ ⬜ Demodan sonra        │        │
│  │ • Malzeme + tek gece    │  │ • Mutfak upgrade        │        │
│  │ • Silah dükkanı: sonra  │  │ • Lounge upgrade        │        │
│  │ • Upgrade dükkanı: sonra│  │ • Sandalye ekleme       │        │
│  └─────────────────────────┘  └─────────────────────────┘        │
│                                                                  │
│  ┌─────────────────────────┐                                     │
│  │ StockManager            │                                     │
│  │ 🔶 kısmen               │                                     │
│  │ • Buzdolabı ⬜          │                                     │
│  │ • Malzeme stok ✅       │                                     │
│  │ • Silah envanteri: sonra│                                     │
│  └─────────────────────────┘                                     │
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

"Sonra" yazan parçalar demodan sonradır.

- **Mutfak:** `CookingStation`, `ServingCounter`, `IngredientSource` ve `RecipeDatabase`. İstasyonda tarif seçilir, malzemeler takım stokundan (`StockManager`) elle taşınır, sonuncusu gelince pişme başlar.
- **Müşteriler:** `CustomerSpawner` ve `CustomerAgent` ile müşteri gündüz `Game.unity`'ye gelir, boş koltuğu olan bir restoranı itibara göre seçer (5.2), oturur ve gider. Gün bitince herkes kalkar. Oturunca rastgele bir tarif ister. Oyuncular yemeği tezgâhtan veya elden servis eder, doğru servis takıma para ve itibar kazandırır.

### 2.3 Night Phase Systems (Gece Fazı Sistemleri)

Bugün gece fazında kamera, ışık ve cursor kilidi değişir, gündüz HUD'unun yerini gece HUD'u alır, mutfak etkileşimi kapanır, oyuncular tabancayla savaşır, rakip kasa soyulabilir (kurallar 4.3'te). Kalanı ⬜ hedef tasarımdır. "Sonra" yazan parçalar demodan sonradır.

```
┌──────────────────────────────────────────────────────────────────┐
│                       NIGHT PHASE SYSTEMS                        │
├──────────────────────────────────────────────────────────────────┤
│                                                                  │
│  ┌─────────────────────────┐  ┌─────────────────────────┐        │
│  │ PlayerHealth            │  │ PlayerCombat            │        │
│  │ ✅                      │  │ ✅                      │        │
│  │ • Hasar hesap           │  │ • Varsayılan tabanca    │        │
│  │ • Ölüm/Respawn          │  │ • Tek gecelik           │        │
│  │ • Friendly fire (yok)   │  │ • Silah türleri: sonra  │        │
│  └─────────────────────────┘  └─────────────────────────┘        │
│                                                                  │
│  ┌─────────────────────────┐  ┌─────────────────────────┐        │
│  │ PlayerHeist             │  │ EconomyManager          │        │
│  │ ✅                      │  │ ✅                      │        │
│  │ • Para çalma            │  │ • Kasa içeriği          │        │
│  │ • Para taşıma           │  │ • Çalınabilir miktar    │        │
│  │ • Para düşürme          │  │                         │        │
│  └─────────────────────────┘  └─────────────────────────┘        │
│                                                                  │
│  ┌─────────────────────────┐                                     │
│  │ SpectatorSystem         │                                     │
│  │ ⬜ Demodan sonra        │                                     │
│  │ • Ölüm sonrası izleme   │                                     │
│  │ • Respawn timer ✅      │                                     │
│  └─────────────────────────┘                                     │
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

---

## 3. Oyuncu Sınıfları (Player Classes)

⬜ **Demodan sonra.**

```
┌──────────────────────────────────────────────────────────────────┐
│                      PLAYER CLASSES                              │
├──────────────────────────────────────────────────────────────────┤
│                                                                  │
│  ┌────────────────────────────────────────────────────────────┐  │
│  │                        CHEF                                │  │
│  │  • Gündüz: Yemekleri daha hızlı pişirir                    │  │
│  │  • Gece: Standart yetenekler                               │  │
│  └────────────────────────────────────────────────────────────┘  │
│                                                                  │
│  ┌────────────────────────────────────────────────────────────┐  │
│  │                       RUNNER                               │  │
│  │  • Gündüz: Müşterilere yemekleri daha hızlı taşır          │  │
│  │  • Gece: Standart yetenekler                               │  │
│  └────────────────────────────────────────────────────────────┘  │
│                                                                  │
│  ┌────────────────────────────────────────────────────────────┐  │
│  │                      FIGHTER                               │  │
│  │  • Gündüz: Standart yetenekler                             │  │
│  │  • Gece: Özel silahları kullanabilir                       │  │
│  └────────────────────────────────────────────────────────────┘  │
│                                                                  │
│  NOT: Tüm sınıflar her görevi yapabilir, sınıf sadece bonus     │
│       sağlar.                                                    │
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

---

## 4. Ekonomi Sistemi

Takım bakiyesi `EconomyManager` içinde ✅ (başlangıç $200, `DayPhaseSettings.asset`). Kasa ve soygun ✅, kalan kaynaklar ve harcamalar aşağıdaki tablolarda.

### 4.1 Para Kaynakları
| Kaynak | Açıklama | Durum |
|--------|----------|-------|
| Müşteri siparişi | Başarılı teslimat = para + itibar | ✅ |
| Çalınan para | Gece fazında düşman kasasından | ✅ |
| Düşman ölümü | Direkt para yok, sadece itibar etkisi | ✅ |

### 4.2 Harcama Alanları
| Alan | Açıklama | Durum |
|------|----------|-------|
| Malzeme Dükkanı | Paketle malzeme ve bir geceliğine takım güçlendirmesi (fazladan can, hızlı ayakkabı). Sadece gündüz, takımın kendi dükkanında açılır | ✅ |
| Upgrade Dükkanı | Mutfak ve lounge geliştirmeleri | ⬜ Demodan sonra |
| Silah Dükkanı | Gece savaşı için silahlar | ⬜ Demodan sonra (demoda tek silah var) |
| Sahte Müşteri | Düşmana sabotaj | ⬜ Demodan sonra |

### 4.3 Kasa Sistemi

✅ Sayılar `NightPhaseSettings.asset` içindedir.

- **Gecelik sınır:** Bir takım gecede en fazla, gece başlarken kasasında olanın %30'unu kaybeder. Bir seferde bu sınırın yarısı alınır. Geri gelen para yeniden çalınabilir, çünkü sınır takımın kaybı içindir.
- **Alma:** Rakip kasada E 2 saniye basılı tutulur. Bırakmak, uzaklaşmak, vurulmak veya ölmek iptal eder. E basılı kaldıkça alma baştan başlar. Kendi kasana koymak anlıktır.
- **Taşıma:** Para taşıyan %70 hızla gider.
- **Düşen para:** Ölen veya oyundan çıkan hırsızın çantası yere düşer. Paranın sahibi takımdan biri üstünden geçerse para hemen kasaya döner, rakip geçerse taşımaya devam eder.
- **Gece sonu:** Yerine ulaşmamış para çalındığı takıma döner. Toplam para soygunla artmaz veya azalmaz.
- **Bildirim:** Soyulan takım paranın çalındığını hemen görür (`stealAlarm` ile kapanır) ve geri dönünce haber alır. Hırsızın takımı para kasaya girince haber alır.
- Miktarın servis edilen yemek değerine bağlanması ⬜, denemelerden sonra.

```
┌─────────────────────────────────────────────────────────┐
│                    KASA SİSTEMİ                         │
├─────────────────────────────────────────────────────────┤
│                                                         │
│  • Her takımın bir kasası var                           │
│  • Gündüz kazanılan para kasaya gider                   │
│  • Gece düşman kasasından çalınabilir                   │
│  • Çalınabilir miktar:                                  │
│    - Servis edilen yemek değerine bağlı                 │
│    - Kasadaki mevcut paraya bağlı                       │
│  • Kilit veya tuzak YOK                                 │
│  • Kamp yapma discourage edilir (ölüm = itibar kaybı)   │
│                                                         │
└─────────────────────────────────────────────────────────┘
```

---

## 5. İtibar (Reputation) Sistemi

✅ `ReputationManager`. İki takım 100 puanı paylaşır, birinin kazandığını diğeri kaybeder. Sahte müşteri demodan sonra.

### 5.1 İtibar Değişimleri
| Eylem | Etki |
|-------|------|
| Başarılı sipariş teslimi | +3 (tarifteki `reputationGain`) |
| Sabrı biten müşteri | -2 (gün bitince giden müşteri sayılmaz) |
| Gece fazında öldürme | +1 |
| Gece fazında ölme | -1 (yani bir öldürme toplam 2 puan kaydırır) |
| Sahte müşteri (başarılı servis), demodan sonra | - İtibar (küçük) |
| Sahte müşteri (başarısız servis), demodan sonra | - İtibar (büyük) |

### 5.2 İtibar Etkileri
Yeni müşteri restoranı itibara göre seçer, ama itibarın etkisi yumuşatılmıştır (`reputationPull` 0,25): %70 itibarlı takıma 100 müşteriden yaklaşık 55'i gelir, geride kalan toparlanabilsin diye. Restoran doluysa diğerine gider.

```
İTİBAR YÜKSEK (%60+)
    │
    ├─► Daha fazla müşteri gelir
    ├─► Daha fazla para kazanılır
    └─► Daha fazla zorluk (sipariş yoğunluğu)

İTİBAR DÜŞÜK (%40-)
    │
    ├─► Daha az müşteri
    ├─► Daha az gelir
    └─► Toparlanma şansı
```

---

## 6. Sahte Müşteri Mekaniği

⬜ **Demodan sonra.**

```
┌─────────────────────────────────────────────────────────┐
│               SAHTE MÜŞTERİ AKIŞI                       │
├─────────────────────────────────────────────────────────┤
│                                                         │
│  1. Takım A, dükkandan sahte müşteri satın alır         │
│                    │                                    │
│                    ▼                                    │
│  2. Rastgele gecikme sonrası düşman restoranında        │
│     sahte müşteri belirir                               │
│                    │                                    │
│                    ▼                                    │
│  3. Normal müşteri gibi sipariş verir                   │
│                    │                                    │
│           ┌───────┴───────┐                             │
│           ▼               ▼                             │
│     SERVİS BAŞARILI   SERVİS BAŞARISIZ                  │
│           │               │                             │
│           ▼               ▼                             │
│     Yemek beğenmeme   BÜYÜK itibar                      │
│     (KÜÇÜK itibar     kaybı                             │
│      kaybı)                                             │
│                                                         │
│  NOT: Satın alan takım için risk veya dezavantaj YOK    │
│                                                         │
└─────────────────────────────────────────────────────────┘
```

---

## 7. Network Mimarisi (NGO)

### 7.1 Senkronizasyon Gereksinimleri

| Sistem | Sync Tipi | Öncelik | Durum |
|--------|-----------|---------|-------|
| Oyuncu pozisyonu | Real-time | Yüksek | ✅ |
| Sağlık/Hasar | Server-authoritative | Yüksek | ✅ |
| Para/İtibar | Server-authoritative | Yüksek | ✅ |
| Faz geçişleri | Server-authoritative | Yüksek | ✅ |
| Sipariş durumu | Server-authoritative | Orta | ✅ `Restaurant` açık siparişleri tutar. Oyuncu servisi Aşama 1 |
| Envanter | Server-authoritative | Orta | ✅ Eldeki tek eşya ve takım malzeme stoku |
| Müşteri spawn | Server-authoritative | Orta | ✅ |

### 7.2 Network Objeler
```
NetworkObjects:

── ✅ İMPLEMENTE ──────────────────────────────

├── Player (Player Animated.prefab)
│   ├── NetworkObject
│   ├── ClientNetworkTransform (owner-authoritative)
│   ├── NetworkRigidbody
│   ├── PlayerMovement (NetworkBehaviour)
│   ├── PlayerInteraction (NetworkVariable - eldeki eşya)
│   └── PlayerLook (takım rengi, eldeki eşya; ağdan ek veri göndermez)
│
├── GameManager (NetworkVariable - state, timer, round)
├── TeamManager (NetworkList - takım oyuncuları)
├── EconomyManager (NetworkVariable - takım parası)
├── PlayerSpawnManager
│
├── Restaurant (teamId sahnede atanır, NetworkList - açık siparişler)
│   ├── CookingStation (NetworkVariable - pişirme durumu)
│   └── ServingCounter (NetworkList - hazır yemekler)
│
── 🔶 SİPARİŞ VERİYOR, SERVİS YOK ─────────────

├── CustomerSpawner
├── Customer (Customer.prefab - CustomerAgent)
├── Seat (Seat.prefab - SeatAnchor, NetworkVariable - oturan)
│
── ⬜ PLANLANIYOR ──────────────────────────────

├── Restaurant
│   ├── Safe (NetworkVariable - money)
│   ├── Freezer (NetworkVariable - ingredients)
│   └── Upgrades (NetworkVariable - list) — demodan sonra
│
├── Customer
│   └── IsFake (NetworkVariable) — demodan sonra
│
└── DroppedMoney
    ├── Amount (NetworkVariable)
    └── Position (NetworkTransform)
```

---

## 8. Sahne Yapısı

> Build'de 2 sahne var, additive yok. NGO SceneManager ile geçiş. İşaretsiz satırlar sahnede mevcuttur.

```
Scenes/
├── MainMenu.unity               # Menü + Lobi UI
│   ├── NetworkManager (DontDestroyOnLoad)
│   ├── NetworkServices (DontDestroyOnLoad — LobbyManager + RelayManager)
│   ├── SceneController (DontDestroyOnLoad)
│   ├── LoadingScreen (DontDestroyOnLoad)
│   ├── EventSystem
│   └── Canvas (MainMenu + Lobby UI panels)
│
├── Game.unity                   # Ana oyun sahnesi (NetworkManager.SceneManager ile yüklenir)
│   ├── Managers
│   │   ├── GameManager
│   │   ├── TeamManager
│   │   ├── PlayerSpawnManager
│   │   ├── EconomyManager
│   │   ├── LightingManager
│   │   └── CameraManager
│   │       ├── DayCamera (CinemachineCamera — top down, oyuncuyu takip eder)
│   │       └── NightCamera (CinemachineCamera — 3rd person, gündüz düşük priority)
│   ├── RecipeDatabase
│   ├── Directional Light        # Yönü, rengi ve şiddeti LightingManager ile değişir (LightingSettings.asset)
│   ├── Environment
│   │   ├── Ground
│   │   ├── Restaurant_TeamA     # Fırın, ızgara, 4 malzeme kaynağı, servis tezgahı, dükkan, 3 masa, kasa
│   │   ├── Restaurant_TeamB     # Aynı yapı
│   │   ├── NightArena           # Duvarlar, evler, siperler (prefab, yerleşimi `NightArenaLayout.asset`, modelleri `Assets/Art/Arena`)
│   │   ├── Terrace_TeamA/B      # Restoranların zemini, fenerleri ve saksıları, çarpışması yok
│   │   └── Street               # Sokak taşları ve fenerler, çarpışması yok
│   ├── SpawnPoints
│   │   ├── TeamA (TeamA_Spawn0-4)   # Kendi restoranının içinde, iki fazda da aynı
│   │   └── TeamB (TeamB_Spawn0-4)
│   ├── EventSystem
│   └── GameCanvas (DayPhaseHUD, tarif seçim paneli, MatchHud, NightHud, MatchEndScreen)
│
└── Tests/                       # Tek kişilik test sahneleri, build'de yok
```

Her masanın iki koltuğu (`SeatAnchor`) vardır. Müşterilerin yürüme alanı `Environment` üzerindeki NavMeshSurface'tir. Mutfak, masalar veya harita değişince yeniden bake edilir (Tools > Night Arena > Bake NavMesh).

**Gece haritası:** Her restoranın üç kapısı vardır: ön (meydana, 2,8 m), yan (sokağa, 2,2 m) ve arka (kasaya en yakın, 2,2 m). Kapılar arasında sokak, meydan ve arka avlu bulunur. Bloklar sadece mavi yarı için `Assets/Data/Settings/NightArenaLayout.asset` içinde yazılır, kırmızı yarı aynadan üretilir (Tools > Night Arena > Build Prefab). Siper 1,1 m, görüşü kesen blok en az 2,2 m, restoran duvarı 3 m yüksektir. Bloklar `Default` layer'ındadır: `Ground` olsalardı oyuncu siperin üstünden tekrar zıplayıp duvarları aşabilirdi.

---

## 9. Prefab Yapısı

### ✅ Mevcut Prefab'lar
```
Prefabs/
├── Characters/
│   ├── Chef.prefab                # Oyuncunun modeli
│   └── Guest.prefab               # Müşterinin modeli (aynı model, bereli)
│
├── Food/                          # Taşınan malzemeler ve yemekler (RecipeSO/IngredientSO.model)
│
├── Player/
│   ├── Player Animated.prefab     # Aktif player — NetworkObject + ClientNetworkTransform, içinde Chef.prefab
│   └── Armature.prefab            # Model/armature, sahnelerde kullanılmıyor
│
├── Customer/
│   ├── Customer.prefab            # Müşteri (NavMesh), Interactable layer'ında
│   └── DestroyCustomer.prefab     # Eski müşteri çıkış noktası, kullanılmıyor
│
├── Kitchen/
│   └── StationNeeds.prefab        # Bekleyen istasyonların üstündeki resimli malzeme listesi
│
├── Restaurants/
│   └── Seat.prefab                # Müşteri koltuğu (SeatAnchor)
│
├── Restaurant/                    # İstasyon, masa, kasa, para çantası, zemin ve süs modelleri. Script'li nesnelerin `Visual` çocuğu olarak durur
│                                  # Kaynağı docs/visual-style/models, takım rengi PropsTeamA / PropsTeamB malzemesi
│
└── UI/
    ├── LobbyItem.prefab           # Lobi listesi item
    ├── PlayerItem.prefab          # Lobi oda player item
    ├── MatchHud.prefab            # Faz, round, itibar çubuğu, son şans, faz başı duyurusu
    ├── NightHud.prefab            # Nişangâh, can, mermi, para, kasa ipucu, ölüm ekranı
    ├── MatchEndScreen.prefab      # Maç sonucu
    └── RecipeButton.prefab        # Tarif seçim butonu
```

### ⬜ Planlanıyor

Pişirme istasyonu ve servis tezgahı bugün prefab değildir, doğrudan sahnede durur.

```
Prefabs/
├── Restaurants/
│   ├── CookingStation.prefab      # Pişirme istasyonu
│   ├── ServingCounter.prefab      # Servis tezgahı
│   ├── Freezer.prefab             # Buzdolabı
│   └── Safe.prefab                # Kasa
│
├── Customer/
│   └── FakeCustomer.prefab        # Sahte müşteri — demodan sonra
│
├── Combat/
│   └── DroppedMoney.prefab        # NetworkObject — düşürülen para
│
└── UI/
    └── DamageNumber.prefab        # World-space hasar UI
```

---

## 10. ScriptableObject Yapısı

SO sınıfları `Assets/Scripts/Data/`, asset'leri `Assets/Data/` altındadır.

### ✅ Mevcut
```
Assets/Scripts/Data/
├── RecipeSO.cs                    # Tarif: malzemeler, süre, istasyon, fiyat
├── IngredientSO.cs                # Malzeme: ad, ikon, alış fiyatı
├── PlayerSettingsSO.cs            # Hareket, zıplama, etkileşim mesafesi
├── PhaseSettingsSO.cs             # Faz süreleri, min player
├── CombatSettingsSO.cs            # Can, hasar, menzil, şarjör, respawn süresi
└── DayPhaseSettingsSO.cs          # Başlangıç parası, yanma süresi, müşteri sayısı, aralığı, sabır ve yeme süresi

Assets/Data/
├── Recipes/
│   ├── Burger.asset
│   └── Pizza.asset
├── Ingredients/
│   ├── Cheese.asset
│   ├── Dough.asset
│   ├── Meat.asset
│   └── Tomato.asset
└── Settings/
    ├── PhaseSettings.asset
    ├── CombatSettings.asset
    ├── DayPhaseSettings.asset
    └── PlayerSettings.asset
```

### ⬜ Planlanıyor
```
Assets/Scripts/Data/
├── WeaponSO.cs                    # Silah
├── EconomySettingsSO.cs           # Fiyatlar, kazanç çarpanları
├── ReputationSettingsSO.cs        # İtibar formülleri
├── RestaurantLayoutSO.cs          # Başlangıç layout tanımı — demodan sonra
├── PlaceableItemSO.cs             # Yerleştirilebilir obje — demodan sonra
└── UpgradeSO.cs                   # Upgrade — demodan sonra

Assets/Data/
├── Weapons/
│   └── [SilahAdı].asset
│
├── Restaurant/                    # Demodan sonra
│   ├── KitchenItems/              # Fırın, ızgara, kesme tahtası...
│   ├── LoungeItems/               # Masa varyantları
│   └── StorageItems/              # Buzdolabı varyantları
│
└── Upgrades/                      # Demodan sonra
    ├── Permanent/                 # Kalıcı upgrade'ler
    └── RoundBased/                # Round bazlı upgrade'ler
```

---

## 11. Yol Haritası

Yapılacak işler, sıraları ve bitiş kriterleri: [DEVELOPMENT_ROADMAP.md](Documentation/DEVELOPMENT_ROADMAP.md).

---

## 12. Notlar ve Kısıtlamalar

### Oyun Kuralları
- **Etkileşim tuşu E** - Gündüz ve gece aynı. Gündüz sadece kendi restoranında çalışır, birden çok şey yakınsa oyuncunun baktığı seçilir. Space iki fazda da zıplama ✅
- **Gündüz kamerası sabit** - Her takım kendi restoranının tamamını görür, kamera oyuncuyu takip etmez ✅
- **Başlangıç ekipmanı** - Her restoran bir fırın ve bir ızgarayla başlar ✅
- **Tek eşya** - Oyuncu aynı anda tek malzeme veya tek yemek taşır ✅
- **Yanma** - Pişen yemek 15 saniye içinde alınmazsa yanar ✅ (süre Aşama 1'de ayarlanır)
- **Servis tezgahı** - En fazla 3 yemek bekler ✅ (sayı Aşama 1'de ayarlanır). Boş elle E, sabrı en az kalan müşterinin yemeğini verir, istenen yemek yoksa en eskisini
- **Servis** - Yemek müşteriye E ile verilir, tezgahtan geçmesi şart değildir. Yanlış yemek kabul edilmez, oyuncunun elinde kalır ✅ E, yakındaki müşterilerden elindeki yemeği isteyeni seçer
- **Sipariş** - Her müşteri tek sipariş verir. Sadece istediği yemek kabul edilir ve sipariş bir kez teslim edilir 🔶 Aşama 1
- **Yemek yeme** - Yemeği alan müşteri önce yer, bitirince kalkar ✅ (6 saniye, Aşama 1'de ayarlanır)
- **Sabır** - Yemeği zamanında gelmeyen müşteri ödemeden kalkar. Tek kişilik takımda 45 saniye bekler, takımdaki her ek oyuncu için 4 saniye az ✅
- **Müşteri sayısı** - 1'e 1 maçta 4 saniyede bir gelir, aynı anda en fazla 8. Her ek oyuncu müşterileri %20 sıklaştırır, sınırı %15 artırır ✅
- **Malzeme taşıma** - Malzeme takım stokundan istasyona elle taşınır ✅ Kutudan almak stoktan bir eksiltir; kutuya geri koymak, Q ile bırakmak, tarifi iptal etmek, günün bitmesi ve oyuncunun çıkması geri verir. Pişmeye başlayan malzeme geri gelmez. Çıkan oyuncunun elindeki yemek takımın tezgahına konur, tezgah doluysa malzemeleri stoka döner. `ShopSettings.carryIngredients` kapatılırsa pişirmek malzemeyi doğrudan stoktan alır
- **Gündüzden geceye geçiş 3 saniye** ✅
- **AI oyuncu YOK** - Takımlar mevcut oyuncu sayısıyla oynar
- **Friendly fire YOK** - Takım arkadaşına hasar verilemez, mermi içinden geçer ✅
- **Tabanca** - Her oyuncuda gece bir tane var. 100 can, atış başı 25 hasar, saniyede yaklaşık 3 atış, 40 m menzil, 8 mermilik şarjör, 1,4 saniye doldurma (R), yedek mermi sınırsız ✅ (sayılar `CombatSettings.asset`, 2.5'te ayarlanır)
- **Ölüm** - Ölen 4 saniye yerde kalır, sonra kendi tarafında tam canla doğar. Doğduktan sonra 1,5 saniye hasar almaz ve yanıp söner; ateş ederse koruma hemen biter. Gece bitince herkes tam canla kendi restoranına döner ✅
- **Satın alınan silahlar tek gecelik** - Her gece yeniden alınmalı ⬜ demodan sonra
- **Kasa koruması YOK** - Kilit veya tuzak yok

### Teknik Kısıtlamalar
- Maksimum 10 oyuncu (5v5)
- Server-authoritative ekonomi ✅
- ⬜ Client-side prediction hareket için (bugün hareket owner-authoritative)
- ⬜ Server reconciliation combat için

---

*Bu döküman Ristorante Rumble oyun tasarım dökümanıdır (GDD). Teknik detaylar için bkz. [TECH_ARCHITECTURE.md](TECH_ARCHITECTURE.md).*

