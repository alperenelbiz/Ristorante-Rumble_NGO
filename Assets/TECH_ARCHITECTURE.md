# Ristorante Rumble — Teknoloji & Mimari Kılavuzu

> Son Güncelleme: 23 Aralık 2026
> Versiyon: 1.1

**İşaretler:** ✅ kodda var · 🔶 kısmen var · ⬜ hedef tasarım, henüz yazılmadı · **Demodan sonra** ilk demoda yer almaz. ⬜ bölümlerdeki sınıf, dosya ve prefab adları öneridir. Aşama numaraları [yol haritasındaki](Documentation/DEVELOPMENT_ROADMAP.md) aşamalardır.

---

## 1. Teknoloji Stack'i

### 1.1 Kesinleşen Teknolojiler

| Katman | Teknoloji | Versiyon | Rol |
|--------|-----------|----------|-----|
| Engine | Unity 6 LTS | 6000.3.9f1 | Oyun motoru |
| Rendering | URP | 17.3.0 | Render pipeline |
| Network | Netcode for GameObjects (NGO) | 2.9.2 | Multiplayer framework |
| Transport | Unity Transport + Relay | 2.6.0 / Multiplayer Services 2.1.2 | NAT traversal, P2P bağlantı |
| Matchmaking | Unity Lobby | Multiplayer Services 2.1.2 | Lobi oluşturma/katılma |
| Auth | Unity Authentication | 3.6.0 | Anonim kimlik doğrulama |
| Input | Input System | 1.18.0 | Yeni input framework |
| Camera | Cinemachine | 3.1.4 | Çift kamera sistemi |
| UI | uGUI + TextMeshPro | 2.0.0 | Kullanıcı arayüzü |
| Navigation | AI Navigation (NavMesh) | 2.0.10 | Müşteri pathfinding |
| Testing | ParrelSync | 1.5.2 | Lokal multi-instance test |
| Testing | Unity Test Framework | 1.6.0 | EditMode ve PlayMode testleri (`Assets/Tests`) |
| CI | GitHub Actions | - | Proje kontrolü, derleme, testler, build ([docs/CI.md](../docs/CI.md)) |

### 1.2 Eklenecek Teknolojiler

| Teknoloji | Ne Zaman | Neden |
|-----------|----------|-------|
| DOTween veya LeanTween | Aşama 5 | UI animasyon, VFX juice |
| NaughtyAttributes | Hemen (henüz eklenmedi) | Inspector UX (Button, ShowIf, ReadOnly) |

### 1.3 Kullanılmayacaklar (ve Neden)

| Teknoloji | Neden Kullanılmıyor |
|-----------|---------------------|
| UI Toolkit | Mevcut uGUI çalışıyor, in-world UI desteği zayıf, migration overhead |
| DOTS / ECS | Proje ölçeği gerektirmiyor, NGO zaten GameObject-based |
| Dedicated Server | Host-mode + Relay yeterli, sunucu maliyeti yok |
| VContainer (DI) | Küçük ekip, singleton pattern yeterli |
| Addressables | Asset boyutu küçük, standart Resources/direct ref yeterli |
| FishNet / Mirror | NGO zaten entegre, Unity ekosisteminden çıkmaya gerek yok |
| FMOD / Wwise | Unity Audio şimdilik yeterli |

---

## 2. Mimari Kararlar

### 2.1 Network Topolojisi

```
KARAR: Host-Mode + Unity Relay (kalıcı)

┌─────────────────────────────────────────────┐
│              UNITY RELAY SERVER              │
│          (NAT traversal, routing)            │
└──────────────────┬──────────────────────────┘
                   │
       ┌───────────┼───────────┐
       │           │           │
  ┌────▼───┐  ┌───▼────┐  ┌───▼────┐
  │  HOST  │  │ CLIENT │  │ CLIENT │  ... (max 10)
  │ Server │  │   2    │  │   3    │
  │+Client │  │        │  │        │
  └────────┘  └────────┘  └────────┘
```

**Kurallar:**
- Tüm authoritative logic `IsServer` kontrolü arkasında
- Client sadece input gönderir (RPC), server state değiştirir
- Ekonomi ✅, itibar ✅, hasar ✅ — hep server-authoritative
- Hareket ✅ — client-authoritative (`ClientNetworkTransform`, owner authority)
- Host advantage minimal: bu casual/arkadaş grubu oyunu, ranked değil

### 2.2 Kamera Sistemi (Çift Mod)

```
KARAR: Gündüz top-down fixed, Gece 3rd person shooter

┌──────────────────────────────────────────────────────┐
│                    GÜNDÜZ FAZI                         │
│                                                       │
│   Kamera: Top-down fixed (Overcooked style)          │
│   Açı: ~60° yukarıdan                                │
│   Kontrol: WASD 4-yön hareket, E = etkileşim         │
│   Cinemachine: CinemachineCamera, takım başına sabit  │
│                                                       │
│   ┌─────────────────────────────┐                    │
│   │        RESTORAN             │                    │
│   │   [P1] [P2]    [Mutfak]    │  ← sabit kamera    │
│   │   [P3] [P4]    [Tezgah]    │    tüm alanı       │
│   │        [P5]    [Müşteriler] │    kapsıyor         │
│   └─────────────────────────────┘                    │
└──────────────────────────────────────────────────────┘

┌──────────────────────────────────────────────────────┐
│                     GECE FAZI                         │
│                                                       │
│   Kamera: 3rd person follow (shooter)                │
│   Açı: Oyuncunun arkası, omuz üstü                   │
│   Kontrol: WASD + mouse look, sol tık = ateş         │
│   Cinemachine: CinemachineCamera + 3rdPersonFollow   │
│                                                       │
│          ┌───┐                                       │
│          │ P │ ← oyuncu                              │
│          └─┬─┘                                       │
│            │                                         │
│         [Kamera]  ← arkadan takip                    │
│                                                       │
│   Harita: Açık alan, restoranlar arası savaş alanı   │
└──────────────────────────────────────────────────────┘
```

**Bugün kodda:**
- ✅ `CameraManager.cs` — Faz geçişinde kamera modunu değiştirir
- ✅ İki ayrı `CinemachineCamera` (gündüz + gece), priority swap ile smooth geçiş
- ✅ Geçiş ve gece fazında cursor lock, gündüz cursor free
- ✅ Gündüz kamerası sabittir ve kendi restoranının tamamını gösterir (62°). Yeri her `Restaurant` altındaki `DayViewpoint`'tir, restoran büyürse o taşınır
- ✅ Gece kamerası oyuncuyu omuz üstünden takip eder, fareyle bakılır ve duvarın önünde kalır: `CinemachineThirdPersonFollow` > Avoid Obstacles, `Default` ve `Ground` layer'ları. Near clip 0,1 m, yoksa duvara değen kamera duvarın içini görür

### 2.3 Movement Sistemi (Çift Mod)

```
KARAR: Faz bazlı hareket kontrolü

GÜNDÜZ (Top-Down):
  - WASD = 4/8 yönlü hareket (mevcut gibi)
  - E = etkileşim (yemek al, koy, servis et)
  - Q = eldekini bırak
  - Space = zıpla
  - Shift = sprint (opsiyonel)
  - Rigidbody, client-authoritative

GECE (3rd Person Shooter):
  - WASD = karakter hareketi (kameraya göre yön)
  - Mouse = bakış yönü (kamera orbit)
  - Sol tık = ateş
  - Sağ tık = nişan alma / zoom
  - E = etkileşim
  - R = reload
  - Space = zıpla
  - Shift = sprint
  - Rigidbody, client-authoritative hareket
  - Server-authoritative hit detection + hasar
```

**Bugün kodda:** ✅ Tek `PlayerMovement.cs` iki fazda da aynı çalışır: WASD dünya eksenlerine göre hareket, Shift sprint, Space zıplama. Zıplama, `Ground` layer'ındaki zemini raycast ile kontrol eder. Oyuncular birbirini itmez, içinden geçer: herkes diğerini biraz gecikmeli gördüğü için itiş ikisini birden haritadan kaydırıyordu. Etkileşim `PlayerInteraction.cs` içindedir ve sadece gündüz çalışır: E ile al, pişir ve koy, Q ile bırak. Etkileşilebilir objeler `Interactable` layer'ındadır.

**Hedef (Aşama 2):**
- ⬜ `PlayerMovement.cs` → faz bazlı input mapping değişimi
- ⬜ Veya iki ayrı script: `DayMovement.cs` + `NightMovement.cs` (tercih edilen — separation of concerns)
- ⬜ Input Action Map swap: "DayPhase" map ↔ "NightPhase" map

### 2.4 Combat Sistemi (Shooter-Lite)

✅ Varsayılan tabanca. Demoda tek silah odur, satın alınabilir silahlar **demodan sonra**.

```
KARAR: Tabanca + yakın dövüş karışık shooter-lite

SILAH SİSTEMİ:
┌────────────────────────────────────────────┐
│  Varsayılan: Tabanca (sonsuz mermi, düşük hasar)
│  Satın alınabilir:
│  ├── Pompalı tüfek (yüksek hasar, yavaş)
│  ├── SMG (hızlı, düşük hasar, spread)
│  ├── Tava / Bıçak (melee, yüksek hasar, kısa menzil)
│  └── [genişletilebilir — WeaponSO sistemi]
│
│  Kurallar:
│  • Silahlar tek gecelik (her gece sıfırlanır)
│  • Varsayılan tabanca her zaman var
│  • Friendly fire YOK
│  • Ölüm = respawn timer + küçük itibar kaybı
└────────────────────────────────────────────┘

NETWORK AKIŞI:
  Client: Ateş input → kendi atışını hemen gösterir → ShootRpc(çıkış noktası, nişan noktası, rakip ve onu gördüğü yer) → Server
  Server: faz, can, şarjör, atış hızı ve çıkış noktasını denetler → kendi raycast'i → hasar → HP
  Server: ShotRpc → diğer client'lar, HitConfirmedRpc → sadece atan
```

**Bugün kodda (✅):**
- `PlayerCombat` — hitscan atış, şarjör, doldurma. Nişan ekranın ortasıdır ama mermi oyuncudan çıkar, yani önündeki duvarı geçemez
- `PlayerHealth` — can, ölüm, kendi tarafında doğma. En yüksek can tek yerde: `MaxHealth`. Ölüm server'da bir kez `GameEvents.PlayerKilled` yayınlar
- Hareket owner'da olduğu için doğma noktasına owner ışınlar, server oyuncuyu oraya varınca diriltir
- Doğma koruması: `respawnProtection` (1,5 sn) boyunca `TakeDamage` reddedilir. Server'ın kabul ettiği ilk atış korumayı bitirir
- Gecikme telafisi: atan, rakibi ekranında nerede gördüğünü yollar. Server bu yeri rakibin kendi tuttuğu konum geçmişinde (`PositionHistory`) arar, bulduğu ana göre isabeti hesaplar. En çok `maxRewind` (0,3 sn) geriye gider; duvarlar bugünkü yerindedir, yeniden doğan oyuncunun geçmişi silinir
- Atış hızı: `fireIntervalGrace` (0,3 sn) kayıp yüzünden birlikte gelen iki atışı kabul eder, ortalama hız artmaz
- Görünüş: `PlayerCombatLook` ve `CharacterPistol` her client'ta ağdaki durumdan hesaplar. Klipler `ChefNight.fbx`, silah `Pistol.fbx`

**Hedef (⬜, demodan sonra):** `WeaponSO` ve silah değiştirme

### 2.5 Data Architecture (ScriptableObject-Driven)

SO sınıfları `Assets/Scripts/Data/`, asset'leri `Assets/Data/` altındadır. `RecipeDatabase` tarif ve malzemeleri index'e çevirir.

```
Assets/Scripts/Data/
├── ✅ RecipeSO.cs
├── ✅ IngredientSO.cs
├── ✅ PlayerSettingsSO.cs               # Hareket, zıplama, etkileşim mesafesi
├── ✅ PhaseSettingsSO.cs                # Faz süreleri, geçiş kuralları
├── ✅ LightingSettingsSO.cs             # Gündüz ve gece ışığı, gökyüzü, geçiş süresi, kamera görüntüsü
├── ✅ ShopSettingsSO.cs                 # Başlangıç stoku, sabah tamamlaması, paket, güçlendirmeler
├── ✅ DayPhaseSettingsSO.cs             # Başlangıç parası, yanma süresi, müşteri sayısı, aralığı ve sabrı (oyuncu sayısına göre), itibarın etkisi, yeme süresi
├── ✅ HudStyleSO.cs                     # Arayüz renkleri, yazı boyları, bildirim süreleri
├── ⬜ WeaponSO.cs
├── ⬜ EconomySettingsSO.cs              # Fiyatlar, kazanç çarpanları
├── ✅ MatchSettingsSO.cs                # İtibar miktarları, kazanma, maç sonu
├── ✅ CombatSettingsSO.cs               # Can, hasar, menzil, şarjör, respawn süresi
└── ⬜ UpgradeSO.cs                      # Demodan sonra

Assets/Data/
├── Recipes/
│   ├── ✅ Burger.asset
│   ├── ✅ Pizza.asset
│   └── ...
│
├── Ingredients/
│   ├── ✅ Cheese.asset
│   ├── ✅ Dough.asset
│   ├── ✅ Meat.asset
│   ├── ✅ Tomato.asset
│   └── ...
│
├── Settings/
│   ├── ✅ PhaseSettings.asset
│   ├── ✅ CombatSettings.asset
│   ├── ✅ DayPhaseSettings.asset
│   ├── ✅ HudStyle.asset
│   ├── ✅ NightArenaLayout.asset
│   └── ✅ PlayerSettings.asset
│
├── ⬜ Weapons/
│   ├── ⬜ Weapon_Shotgun.asset           # Demodan sonra
│   ├── ⬜ Weapon_SMG.asset               # Demodan sonra
│   ├── ⬜ Weapon_Pan.asset               # Melee, demodan sonra
│   └── ...
│
└── ⬜ Upgrades/                          # Demodan sonra
    ├── ⬜ Upgrade_BetterOven.asset
    ├── ⬜ Upgrade_ExtraChair.asset
    └── ...
```

**Ayar nereye yazılır:**

Oyunun dengesini değiştiren her sayı bir ScriptableObject'tedir. Kod yazmadan, `Assets/Data` altındaki asset seçilip Inspector'dan değiştirilir ve bütün sahnelerde geçerli olur.

| Ne değişecek | Asset |
|---|---|
| Tarifin malzemeleri, miktarları, süresi, fiyatı | `Recipes/<tarif>` |
| Malzemenin adı, ikonu, alış fiyatı | `Ingredients/<malzeme>` |
| Faz süreleri, geri sayım, en az oyuncu, yüklenme beklemesi | `Settings/PhaseSettings` |
| Lobi yoklama aralıkları, maçtan dönmeyen üyeyi ve kaybolan host'u bekleme süresi, host'a bağlanma denemelerinin sayısı ve süresi, en büyük paket boyutu | `Settings/LobbySettings` |
| Başlangıç parası, yanma, tezgah kapasitesi, müşteriler | `Settings/DayPhaseSettings` |
| Yürüme, koşma, zıplama, gece bakış hızı ve sınırları, etkileşim mesafesi | `Settings/PlayerSettings` |
| Can, bekleme süresi, hasar, atış hızı, menzil, şarjör, doldurma süresi | `Settings/CombatSettings` |
| Malzeme elle mi taşınır, başlangıç stoku, sabah bedava tamamlanan stok, paket büyüklüğü, güçlendirme fiyatları ve etkileri | `Settings/ShopSettings` |
| Her sesin klipleri, seviyesi, duyulma mesafesi, aynı anda kaç tane çalacağı, adım uzunluğu, müzik geçişi | `Settings/AudioLibrary` |
| Ayarlar ekranının varsayılanları, hassasiyet sınırları, kalite seçenekleri | `Settings/GameOptions` |
| İlk oyun ipuçlarının metinleri | `Settings/HintSettings` |
| Gecelik çalınma sınırı, bir seferde alınan pay, alma süresi, taşırken hız, çanta toplama mesafesi | `Settings/NightPhaseSettings` |

- **Yeni tarif veya malzeme:** Project penceresinde Create > RistoranteRumble ile asset oluştur, `Game.unity` içindeki `RecipeDatabase` listesine ekle. Malzemenin mutfakta alınabilmesi için bir `IngredientSource` da gerekir.
- **Sahneye özel olanlar sahnede kalır:** istasyon, masa ve doğma noktalarının yeri ve sayısı, ışık ve kamera.
- **Teknik sabitler kodda kalır:** ağa gönderme aralığı veya mesafe toleransı gibi, oyun dengesiyle ilgisi olmayan değerler.

**Network'te SO Kullanımı:**
- SO'lar network'te GÖNDERILMEZ
- Network'te sadece ID/index gönderilir (int veya FixedString)
- Her client'ta aynı SO referansları mevcut (build'e dahil)
- Örnek: `StartCookingRpc(stationNetId, recipeIndex=1)` → server `RecipeDatabase.GetRecipe(1)` ile tarifi bulur

### 2.6 State Management

```
⬜ CONNECTION LIFECYCLE (ConnectionManager — State Machine, hedef):

  Offline → Authenticating → InMenu → InLobby → Connecting → Loading → InGame → Disconnecting
     ▲                                                                              │
     └──────────────────────────────────────────────────────────────────────────────┘

✅ GAME STATE (GameManager — NetworkVariable):

  WaitingForPlayers ←→ Starting → DayPhase → Transition → NightPhase
                                     ▲                        │
                                     └────────────────────────┘
                                          (round döngüsü)

  Gece bitince kazanan varsa → GameOver → (returnDelay) → host oturumu kapatır, herkes menüye döner
  Boş kalan takım maçı gündüz veya gece ortasında da GameOver'a götürür
  RoundEnd enum'da var, oyun akışı girmiyor

  Temizlik tek yerde: GameManager.CleanUpPhase. Gündüz biterken DayPhaseCleanup, gece biterken NightPhaseCleanup,
  ikisi de sadece server'da, bir kez ve state değişmeden hemen önce
```

Bağlantı akışını bugün `LobbyManager`, `RelayManager` ve `SceneController` birlikte yürütür. Maç normal bitince `SceneController` herkesi lobi odasına, host çıkınca veya maç başlayamayınca bir mesajla ana menüye döndürür. Çöken bir host veya oyuncu 10 saniyede fark edilir: `MainMenu` sahnesindeki `UnityTransport`, Disconnect Timeout.

Paketler en fazla **1200 bayt** (`maxPacketSize`): `PacketSizeLimit`, NGO'nun varsayılan bağlantısını yalnızca bu farkla kurar. Varsayılan 1400 ile bazı relay bağlantılarında tam boy paketlerin hiçbiri ulaşmadı ve katılma 10 saniyede düştü. Ayar alınabilen paketi de sınırlar, yani herkeste aynı olmalıdır.

Farklı sürümler birlikte oynayamaz: host oyun sürümünü ve paket boyutunu lobiye yazar, uymayan oyuncu odaya girerken nedenini okur ve lobiden çıkar. Paket boyutu aynı zamanda NGO'nun `ProtocolVersion` değeridir, yani lobideki kontrolü bilmeyen eski bir build'i host hemen reddeder. Editör ve yerel build'ler hep 0.1.0 sürümüdür, CI build'leriyle oynayamaz.

Bağlanamayan oyuncu toplam **3 kez** dener (`connectionTries`), **35 saniyeden** (`connectionTimeLimit`) sonra yeni deneme başlamaz. Yükleme ekranında "Trying again (2 of 3)..." yazısını ve ana menüye döndüren Cancel düğmesini görür.

**Singleton'lar (DontDestroyOnLoad):**
- ✅ `NetworkManager` (Unity built-in)
- ✅ `LobbyManager`
- ✅ `RelayManager`
- ✅ `SceneController`
- ✅ `LoadingScreenUI`
- ⬜ `ConnectionManager` (state machine)

**Sahne-bağlı Manager'lar (Game sahnesi):**
- ✅ `GameManager` (NetworkBehaviour)
- ✅ `TeamManager` (NetworkBehaviour)
- ✅ `PlayerSpawnManager` (NetworkBehaviour)
- 🔶 `EconomyManager` (NetworkBehaviour) — takım parası, sipariş kazancı (maç boyu toplamı `GetEarnedByDay`) ve dükkan harcaması
- ✅ `CameraManager`, `LightingManager`, `RecipeDatabase` (MonoBehaviour)
- ✅ `StockManager` ve `ShopManager` (NetworkBehaviour, `Prefabs/Shop/StockAndShop`) — takım stoku, malzeme paketi ve bir gecelik güçlendirme satışı. Güçlendirme geçişle başlar, ertesi sabah biter
- ✅ `ReputationManager` (NetworkBehaviour) — 100 puanlık ortak itibar

**Manager'ı olmayan sistemler:**
- ✅ Savaş: `PlayerHealth` ve `PlayerCombat` oyuncunun üstündedir
- ✅ Mutfak: `CookingStation` ve `ServingCounter` kendi durumlarını tutar
- ✅ Restoranlar: her `Restaurant` (NetworkBehaviour) kendini statik `RestaurantRegistry` sınıfına kaydeder, kayıt her peer'da vardır
- 🔶 Müşteriler: `CustomerSpawner` ve `CustomerAgent`, sadece gündüz gelir, sipariş verir ve sabırları bitince kalkarlar. Oyuncu servisi henüz yok

---

## 3. Restoran Sistemi

**Bugün kodda:** ✅ `Game.unity`'de takım başına bir `Restaurant` var. Her birinde fırın, ızgara, dört malzeme kaynağı servis tezgahı ve toplam altı koltuklu üç masa sahneye sabit yerleştirilmiştir. Koltuklar `SeatAnchor` ile çalışır. Gece soyulan kasanın yeri `Restaurant.Vault`, içindeki para `EconomyManager`'dadır.

Bu bölümün geri kalanı ⬜ hedef tasarımdır:

| Parça | Ne zaman |
|-------|----------|
| Slot sistemi, serbest yerleştirme, upgrade'ler, sahte müşteri, ek silahlar | Demodan sonra |

### 3.1 Restoran Yapısı

⬜ Hedef tasarım. Her takımın bir restoranı var. Restoran sabit bir alan içinde **slot-based yerleşim** sistemi kullanır (yerleştirme demodan sonra).

```
┌─────────────────────────────────────────────────────────┐
│                   RESTORAN LAYOUT                        │
├─────────────────────────────────────────────────────────┤
│                                                          │
│   ┌──────────── MUTFAK ALANI ──────────────┐            │
│   │                                         │            │
│   │  [Slot A1]  [Slot A2]  [Slot A3]       │            │
│   │   Fırın      Tezgah     (boş)          │            │
│   │                                         │            │
│   │  [Slot B1]  [Slot B2]                   │            │
│   │  Buzdolabı   Izgara                    │            │
│   │                                         │            │
│   └─────────────────────────────────────────┘            │
│                                                          │
│   ┌──────────── SERVİS ALANI ──────────────┐            │
│   │                                         │            │
│   │  [Servis Tezgahı] ← yemek buraya konur │            │
│   │                                         │            │
│   └─────────────────────────────────────────┘            │
│                                                          │
│   ┌──────────── LOUNGE ALANI ──────────────┐            │
│   │                                         │            │
│   │  [Masa+Sandalye 1]  [Masa+Sandalye 2] │            │
│   │  [Masa+Sandalye 3]  [Slot: boş]       │            │
│   │                                         │            │
│   └─────────────────────────────────────────┘            │
│                                                          │
│   ┌──────────── ARKA ODA ──────────────────┐            │
│   │  [Kasa]  ← soygun hedefi              │            │
│   └─────────────────────────────────────────┘            │
│                                                          │
└─────────────────────────────────────────────────────────┘
```

### 3.2 Slot Sistemi

⬜ **Demodan sonra.**

Restoran belirli sayıda **slot** içerir. Oyuncular gündüz fazında dükkandan satın aldıkları objeleri boş slotlara yerleştirir.

```
SLOT TİPLERİ:
├── KitchenSlot        → Pişirme ekipmanı yerleştirilebilir
│   ├── Fırın (başlangıç)
│   ├── Izgara (başlangıç)
│   ├── Fritöz (upgrade)
│   └── Kesme Tahtası (upgrade, henüz hiçbir tarif kullanmıyor)
│
├── LoungeSlot         → Masa + sandalye yerleştirilebilir
│   ├── Basit Masa (başlangıç, 2 müşteri)
│   ├── Büyük Masa (upgrade, 4 müşteri)
│   └── VIP Masa (upgrade, 2 müşteri, yüksek bahşiş)
│
├── StorageSlot        → Depolama ekipmanı
│   ├── Buzdolabı (başlangıç, 6 slot)
│   └── Büyük Buzdolabı (upgrade, 12 slot)
│
└── FixedSlot          → Değiştirilemez
    ├── Servis Tezgahı (sabit)
    └── Kasa (sabit)
```

**Yerleştirme Kuralları:**
- Sadece gündüz fazında yerleştirme yapılabilir
- Slot tipi uyumlu olmalı (mutfak slotuna masa konamaz)
- Yerleştirme server-authoritative (client istek gönderir, server onaylar)
- Yerleştirme geri alınabilir (obje kaldırılıp dükkana satılabilir, %50 geri ödeme)

### 3.3 Upgrade Sistemi (Kademeli Reset)

⬜ Kalıcı upgrade'ler, tier sistemi ve sahte müşteri **demodan sonra**. Malzeme stoku ve tek gecelik güçlendirme demoda (Aşama 4).

```
UPGRADE KATEGORİLERİ:

┌─────────────────────────────────────────────────────────┐
│              KALICI (maç boyunca)                        │
├─────────────────────────────────────────────────────────┤
│                                                          │
│  Yapısal Upgrade'ler — satın alındığında kalıcı:        │
│  ├── Ekstra mutfak slotu açma                           │
│  ├── Ekstra lounge slotu açma (daha fazla müşteri)      │
│  ├── Büyük buzdolabı (depolama kapasitesi)              │
│  ├── Daha iyi fırın/ızgara (pişirme hızı +%20)         │
│  └── VIP masa (yüksek bahşişli müşteri çekme)           │
│                                                          │
├─────────────────────────────────────────────────────────┤
│              ROUND BAZLI (her round sıfırlanır)          │
├─────────────────────────────────────────────────────────┤
│                                                          │
│  Taktiksel Alımlar — her round yeniden alınmalı:        │
│  ├── Silahlar (tüm silahlar gece sonunda sıfırlanır)    │
│  ├── Sahte müşteri (tek kullanımlık sabotaj)            │
│  └── Özel buff'lar (hız boost, ekstra HP — tek gece)    │
│                                                          │
├─────────────────────────────────────────────────────────┤
│              TÜKETİME DAYALI (bitene kadar kalıcı)       │
├─────────────────────────────────────────────────────────┤
│                                                          │
│  Malzemeler — depoda kalır, kullanıldıkça azalır:       │
│  ├── Dükkandan satın alınır → buzdolabına gider          │
│  ├── Yemek yapınca tüketilir (stoktan düşer)            │
│  ├── Round sonunda sıfırlanMAZ, kalan stok korunur      │
│  ├── İstediğin zaman dükkandan tekrar alınabilir         │
│  └── Buzdolabı kapasitesi sınırlı (upgrade ile artar)   │
│                                                          │
└─────────────────────────────────────────────────────────┘
```

**Upgrade Tier Sistemi:**
```
Tier 1 (Başlangıç)     → Ücretsiz, default ekipman
Tier 2 (Erken Oyun)    → $100-300, temel iyileştirmeler
Tier 3 (Orta Oyun)     → $500-1000, önemli avantajlar
Tier 4 (Geç Oyun)      → $1500+, güçlü ama pahalı
```

### 3.4 Restoran Network Mimarisi

⬜ Hedef tasarım. Bugün `Restaurant` bir NetworkBehaviour'dır, `teamId` sahnede atanan sabit bir alandır ve takım parası `EconomyManager`'dadır. Malzeme stoku Aşama 4, slotlar ve upgrade listesi demodan sonra.

```csharp
// Her restoran bir NetworkObject
// Restoranlar RestaurantRegistry üzerinden bulunur

Restaurant (NetworkObject)
├── NetworkVariable<int> TeamId
├── NetworkVariable<int> Money           // Takım kasası
├── NetworkList<SlotData> KitchenSlots   // Mutfak slot durumları
├── NetworkList<SlotData> LoungeSlots    // Lounge slot durumları
├── NetworkList<IngredientStack> Fridge  // Buzdolabı içeriği
└── NetworkList<UpgradeId> Upgrades     // Aktif upgrade listesi

SlotData (INetworkSerializable):
├── int SlotIndex
├── int PlacedItemId        // -1 = boş, SO index
├── int ItemTier
└── bool IsUnlocked         // Slot açık mı

UpgradeId (INetworkSerializable):
├── int CategoryIndex       // Hangi kategori (kitchen, lounge, storage)
├── int UpgradeIndex        // SO index
└── bool IsPermanent        // Kalıcı mı, round bazlı mı
```

### 3.5 Yerleştirme Akışı (Network)

⬜ **Demodan sonra.**

```
CLIENT (Owner):                          SERVER:

1. Dükkandan "Izgara" satın al
   → PurchaseItemRpc(itemId) ──────────► 2. Para kontrolü
                                            Envantere ekle
                                            ◄── UpdateInventoryRpc()

3. Mutfak slotuna sürükle
   → PlaceItemRpc(slotIdx, itemId) ───► 4. Slot boş mu? Tip uyumlu mu?
                                            Slot güncelle (NetworkList)
                                            ◄── SlotData değişikliği
                                               tüm client'lara sync

5. Tüm client'larda obje
   slotta görünür
```

### 3.6 İlgili ScriptableObject'ler

⬜ **Demodan sonra.** Sınıflar `Assets/Scripts/Data/`, asset'ler `Assets/Data/` altında olur. Aşağıdaki ağaç ikisini birlikte gösterir.

```
├── Restaurant/
│   ├── RestaurantLayoutSO.cs          # Başlangıç layout tanımı
│   │   ├── initialKitchenSlots[]      # Kaç slot, hangileri açık
│   │   ├── initialLoungeSlots[]       # Başlangıç masa sayısı
│   │   └── fixedItems[]               # Servis tezgahı, kasa pozisyonları
│   │
│   ├── PlaceableItemSO.cs            # Yerleştirilebilir obje base class
│   │   ├── itemName
│   │   ├── icon (Sprite)
│   │   ├── prefab (GameObject)
│   │   ├── slotType (enum: Kitchen, Lounge, Storage)
│   │   ├── tier (int)
│   │   ├── purchaseCost (int)
│   │   ├── sellbackRatio (float, 0.5 = %50)
│   │   └── bonusEffects[]             # Pişirme hızı, müşteri kapasitesi vs.
│   │
│   ├── KitchenItems/
│   │   ├── Item_BasicOven.asset
│   │   ├── Item_Grill.asset
│   │   ├── Item_Fryer.asset
│   │   ├── Item_CuttingBoard.asset
│   │   └── Item_PremiumOven.asset
│   │
│   ├── LoungeItems/
│   │   ├── Item_BasicTable.asset      # 2 müşteri
│   │   ├── Item_LargeTable.asset      # 4 müşteri
│   │   └── Item_VIPTable.asset        # 2 müşteri, yüksek bahşiş
│   │
│   └── StorageItems/
│       ├── Item_BasicFridge.asset     # 6 slot
│       └── Item_LargeFridge.asset     # 12 slot
│
├── Upgrades/
│   ├── UpgradeSO.cs                   # Upgrade base class
│   │   ├── upgradeName
│   │   ├── description
│   │   ├── icon
│   │   ├── cost (int)
│   │   ├── tier (int)
│   │   ├── isPermanent (bool)         # Kalıcı mı round-bazlı mı
│   │   ├── requiredUpgrade (UpgradeSO) # Prerequisite
│   │   └── effects[]                  # Stat modifiers
│   │
│   ├── Permanent/
│   │   ├── Upgrade_ExtraKitchenSlot.asset
│   │   ├── Upgrade_ExtraLoungeSlot.asset
│   │   ├── Upgrade_FasterOven.asset
│   │   └── Upgrade_LargeFridge.asset
│   │
│   └── RoundBased/
│       ├── Upgrade_SpeedBoost.asset
│       └── Upgrade_ExtraHP.asset
```

### 3.7 Restoran Görsel Sistemi

⬜ **Demodan sonra.**

```
YERLEŞTIRME MOD'U (gündüz fazında dükkandan sonra):

1. Oyuncu item satın alır → envantere gider
2. Envaterden item seçer → "yerleştirme modu" aktif
3. Uygun slotlar highlight olur (yeşil outline)
4. Uyumsuz slotlar kırmızı / deaktif
5. Slot'a tıkla → item yerleşir (server onayı sonrası)
6. Yerleşmiş item'a tıkla → kaldır / sat seçeneği

GÖRSEL FEEDBACK:
├── Boş slot: yarı-saydam ghost outline
├── Uyumlu slot (hover): yeşil glow
├── Uyumsuz slot: kırmızı X
├── Yerleşmiş item: tam opak, interact edilebilir
└── Upgrade edilmiş item: altın/parlak VFX border
```

---

## 4. Klasör Yapısı (Hedef)

> ✅ bugün var, ⬜ henüz yazılmadı. ⬜ bir klasörün altındaki her şey de ⬜'dir. Ağaç hedef yapıyı gösterir, var olan her dosyayı listelemez. `Data/Restaurant/` ScriptableObject'leri bölüm 3.6'da açıklanmıştır.

```
Assets/
├── Data/                              # ScriptableObject asset'leri (sınıfları Scripts/Data altında)
│   ├── ✅ Recipes/
│   ├── ✅ Ingredients/
│   ├── ✅ Settings/
│   ├── ⬜ Weapons/
│   ├── ⬜ Upgrades/                    # Demodan sonra
│   └── ⬜ Restaurant/                  # Restoran ekipmanları (bkz. §3.6), demodan sonra
│
├── Prefabs/
│   ├── Player/
│   │   ├── ✅ Player Animated.prefab  # Ana oyuncu (NetworkObject + ClientNetworkTransform)
│   │   └── ⬜ [sınıf varyantları]     # Demodan sonra
│   ├── Restaurants/
│   │   ├── ✅ Seat.prefab             # Müşteri koltuğu (SeatAnchor)
│   │   ├── ⬜ CookingStation.prefab
│   │   ├── ⬜ ServingCounter.prefab
│   │   ├── ⬜ Freezer.prefab
│   │   └── ⬜ Safe.prefab
│   ├── Environment/
│   │   └── ✅ NightArena.prefab       # Gece haritası
│   ├── Customer/
│   │   ├── ✅ Customer.prefab         # NPC müşteri (NavMesh)
│   │   └── ⬜ FakeCustomer.prefab     # Demodan sonra
│   ├── ⬜ Combat/
│   │   └── ⬜ DroppedMoney.prefab     # NetworkObject
│   └── UI/
│       ├── ✅ LobbyItem.prefab
│       ├── ✅ PlayerItem.prefab
│       ├── ✅ RecipeButton.prefab
│       ├── ⬜ OrderBubble.prefab      # World-space sipariş UI
│       └── ⬜ DamageNumber.prefab     # World-space hasar UI
│
├── Scenes/
│   ├── ✅ MainMenu.unity              # Menü + Lobi UI
│   ├── ✅ Game.unity                  # Ana oyun sahnesi (tek sahne)
│   └── ✅ Tests/                      # Tek kişilik test sahneleri, build'de yok
│
├── Scripts/                           # RistoranteRumble assembly'si
│   ├── Core/
│   │   ├── ✅ SceneController.cs      # Sahne geçişleri, menüye dönüş
│   │   ├── ✅ GameEvents.cs           # Static event channel'lar + GameState
│   │   └── ⬜ ConnectionManager.cs    # Bağlantı state machine
│   │
│   ├── Data/                          # ScriptableObject sınıfları (bkz. §2.5)
│   │
│   ├── Network/
│   │   ├── ✅ RelayManager.cs
│   │   └── ✅ InsideNetcode/PacketSizeLimit.cs  # NGO'nun kendi assembly'sine derlenir
│   │
│   ├── Lobby/
│   │   ├── ✅ LobbyManager.cs         # Lobi, ready, oyun başlatma, maçtan sonra odaya dönüş
│   │   └── ✅ LobbyRoom.cs            # Lobi verisinin anlamı: kaçıncı maç, kim odada, kim hazır
│   │
│   ├── Game/                          # Oyun state yönetimi
│   │   ├── ✅ GameManager.cs          # Ana state machine + gündüz/gece geçişleri
│   │   ├── ✅ TeamManager.cs
│   │   ├── ✅ LightingManager.cs      # Güneş, ambient, gökyüzü ve post processing: gündüz/gece arası geçiş
│   │   ├── ✅ FirstUseWarmUp.cs       # Kavgada ilk kez görünenleri sahne açılırken bir kez çizer, oyun o an takılmasın diye
│   │   ├── 🔶 EconomyManager.cs       # Takım parası, sipariş kazancı, dükkan harcaması
│   │   └── ✅ ReputationManager.cs
│   │
│   ├── Characters/
│   │   ├── ✅ CharacterBody.cs        # Yürüme/koşma, kıyafet rengi
│   │   ├── ✅ CharacterHands.cs       # Tabağı alma, düz taşıma, bırakma
│   │   ├── ✅ PlayerLook.cs           # Takım rengi, eldeki eşya
│   │   ├── ✅ CharacterPistol.cs      # Tabancayı çekme, doldurma, ateş
│   │   ├── ✅ PlayerCombatLook.cs     # Nişan, atış çizgisi, vurulma, ölüm
│   │   └── ✅ CustomerLook.cs         # Oturma, sipariş, yeme, kalkma
│   │
│   ├── Player/
│   │   ├── ✅ PlayerMovement.cs       # Bugünkü tek hareket script'i
│   │   ├── ✅ PlayerInteraction.cs    # Gündüz etkileşim (al, pişir, tezgaha koy)
│   │   ├── ✅ PlayerSpawnManager.cs
│   │   ├── ⬜ PlayerController.cs     # Ana entry point, faz yönetimi
│   │   ├── ⬜ DayMovement.cs          # Top-down hareket
│   │   ├── ⬜ NightMovement.cs        # 3rd person shooter hareket
│   │   ├── ⬜ PlayerInventory.cs      # Envanter (NetworkVariable)
│   │   ├── ✅ PlayerHealth.cs         # Can, ölüm, yeniden doğma
│   │   ├── ✅ PlayerCombat.cs         # Atış ve şarjör
│   │   └── ✅ PositionHistory.cs      # Gecikme telafisi için son konumlar
│   │
│   ├── Camera/
│   │   ├── ✅ CameraManager.cs        # Faz bazlı kamera swap
│   │   └── ⬜ NightCameraController.cs # 3rd person kamera ayarları
│   │
│   ├── Map/
│   │   ├── ✅ ArenaLayoutSO.cs        # Gece haritasının blokları, tek yarı
│   │   └── ✅ Editor/NightArenaBuilder.cs # Yerleşimden prefab üretir, NavMesh bake eder
│   │
│   ├── Restaurants/
│   │   ├── ✅ Restaurant.cs           # Takım restoranı: istasyonlar, tezgah, koltuklar
│   │   ├── ✅ RestaurantRegistry.cs   # Takıma göre restoran bulma (statik)
│   │   ├── ✅ SeatAnchor.cs           # Koltuk ve doluluk durumu
│   │   ├── ✅ NightLamp.cs            # Fenerler gece yanar
│   │   ├── ⬜ SlotSystem.cs           # Slot logic, yerleştirme/kaldırma — demodan sonra
│   │   └── ⬜ UpgradeManager.cs       # Upgrade satın alma, kademeli reset — demodan sonra
│   │
│   ├── Customer/
│   │   ├── ✅ CustomerSpawner.cs
│   │   ├── ✅ CustomerAgent.cs        # NPC AI + NavMesh
│   │   └── ⬜ FakeCustomerSystem.cs   # Demodan sonra
│   │
│   ├── Audio/                         # Hiçbir kurala karar vermez, sadece dinler
│   │   ├── ✅ AudioManager.cs         # Kaynak havuzu, aynı anda çalma sınırı, müzik geçişi, oyuncudaki dinleyici
│   │   ├── ✅ GameSounds.cs           # Faz, süre, para, sipariş, istasyon ve buton sesleri
│   │   ├── ✅ PlayerSounds.cs         # Adım, al/bırak, para alma; atış, can ve şarjör için metotlar
│   │   └── ✅ CustomerSounds.cs       # Servis edildi, kızıp gitti
│   │
│   ├── Settings/
│   │   ├── ✅ GameSettings.cs         # Oyuncunun ayarları, PlayerPrefs'te "Settings." ile başlar
│   │   └── ✅ GameSettingsLoader.cs
│   │
│   ├── DayPhase/                      # Gündüz fazı sistemleri
│   │   ├── ✅ CookingStation.cs
│   │   ├── ✅ ServingCounter.cs
│   │   ├── ✅ CounterDishes.cs        # Tezgahtaki yemekleri gösterir
│   │   ├── ✅ IngredientSource.cs
│   │   ├── ✅ RecipeDatabase.cs
│   │   ├── ✅ NetworkStructs.cs       # Ağdan giden struct'lar
│   │   ├── ⬜ OrderSystem.cs
│   │   └── ⬜ ShopManager.cs
│   │
│   ├── ⬜ NightPhase/                 # Gece fazı sistemleri
│   │   └── ⬜ SpectatorSystem.cs      # Demodan sonra
│   │
│   ├── UI/
│   │   ├── ✅ MainMenuUI.cs
│   │   ├── ✅ LobbyBrowserUI.cs
│   │   ├── ✅ CreateLobbyUI.cs
│   │   ├── ✅ LobbyRoomUI.cs
│   │   ├── ✅ LobbyItemUI.cs
│   │   ├── ✅ LoadingScreenUI.cs
│   │   ├── ✅ NetworkManagerUI.cs     # Debug UI
│   │   ├── ✅ SettingsUI.cs           # Ayarlar ekranı, menüde ve oyunda aynı prefab
│   │   ├── ✅ PauseMenuUI.cs          # Esc: maç sürer, "Player" input map'i kapanır
│   │   ├── HUD/
│   │   │   ├── ✅ DayPhaseHUD.cs      # Para, süre, eldeki eşya
│   │   │   ├── ✅ RecipeSelectUI.cs   # Tarif seçim paneli
│   │   │   ├── ✅ HintsUI.cs          # İlk oyun ipuçları, metinler HintSettings'te
│   │   │   ├── ✅ MatchHud.cs         # Faz, itibar, son şans, faz duyurusu
│   │   │   ├── ✅ NightHud.cs         # Can, mermi, isabet, para, kasa ipucu, ölüm ekranı
│   │   │   ├── ✅ MatchEndScreen.cs   # Sonuç, birkaç sayı, menüye dönüş
│   │   │   └── ✅ Views/              # Sadece verilen değeri gösteren küçük parçalar
│   │   ├── ✅ Style/                  # HudStyle'ı uygulayan parçalar, oyuncuya görünen metinler
│   │   └── World/
│   │       ├── ✅ CookingProgressUI.cs
│   │       ├── ✅ StationNeedsUI.cs   # Bekleyen istasyonların malzeme listesi
│   │       ├── ✅ FloorLabel.cs       # Yer etiketleri: sadece gündüz, meşgul istasyonda gizli
│   │       ├── ✅ OrderBubbleUI.cs    # Müşteri sipariş baloncuğu
│   │       ├── ⬜ PlayerNameUI.cs     # Oyuncu isim etiketi
│   │       └── ⬜ DamageNumberUI.cs
│   │
│   └── Testing/                       # Debug paneli ve test sahnesi araçları
│       ├── ✅ DebugPanel.cs
│       └── ✅ TestBootstrap.cs
│
├── Tests/                             # Otomatik testler, CI'da çalışır
│   ├── ✅ EditMode/                   # Sahne bağlantıları
│   └── ✅ PlayMode/                   # Mutfak kuralları ve pişirme akışı
│
├── ⬜ Art/                            # Görsel asset'ler
│   ├── Models/
│   ├── Textures/
│   ├── Materials/
│   ├── Animations/
│   └── VFX/
│
├── ✅ Audio/                         # Hepsini `tools/make_sounds.py` üretir, elle değiştirilmez
│   ├── Music/                         # Menü, gündüz, gece döngüleri
│   └── SFX/
│
├── ✅ InputSystem_Actions.inputactions # Tüm input map'ler
│
└── Packages/                          # Projeye kopyalanmış üçüncü parti paketler
    ├── ✅ Character/                  # Oyuncu modeli ve animasyonları
    └── ✅ ParrelSync-master/
```

---

## 5. Network Authority Matrisi

Her sistemin network authority modeli:

| Sistem | Authority | Sync Yöntemi | Açıklama | Durum |
|--------|-----------|-------------|----------|-------|
| Player Movement | **Owner (Client)** | ClientNetworkTransform | Responsive hareket, host-mode'da kabul edilebilir | ✅ |
| Karakter görünüşü | **Herkes kendi hesaplar** | Yok | Pozlar konumdan, eldeki eşyadan, `CustomerState`'ten ve siparişten çıkar, animasyon ağdan gönderilmez | ✅ |
| Health/HP | **Server** | NetworkVariable<int> | Hile koruması | ✅ |
| Ekonomi (para) | **Server** | NetworkVariable<int> | Kesinlikle server-authoritative | ✅ |
| İtibar | **Server** | NetworkVariable<float> | Kesinlikle server-authoritative | ⬜ |
| Pişirme istasyonu | **Server** | NetworkVariable<CookingStationData> | Server takım, mesafe ve faz kontrolü yapar. `Waiting` durumunda `Delivered`, getirilen malzemeleri bit bit tutar | ✅ |
| Servis tezgahı | **Server** | NetworkList<int> | Hazır yemeklerin tarif index'leri. Her yer için bir kayıt, boş yer -1. Liste boyu değişmez, çünkü değişim anında katılan client eklemeyi iki kez alır | ✅ |
| Eldeki eşya | **Server** | NetworkVariable<CarriedItemData> | Oyuncu tek eşya taşır | ✅ |
| Silah ateşleme | **Client input → Server validation** | RPC | Client ateş eder, server faz, şarjör, hız ve çıkış noktasını denetler | ✅ |
| Hit Detection | **Server** | Server-side raycast | Anti-cheat | ✅ |
| Hasar hesaplama | **Server** | RPC + NetworkVariable | Server hesaplar, HP günceller | ✅ |
| Müşteri spawn | **Server** | Server spawn | NPC yönetimi. Oturan müşterinin yerini client hareket mesajından değil, koltuğundan alır | ✅ |
| Sipariş | **Server** | NetworkList<OrderData> | `Restaurant` açık siparişleri tutar. Sabrın bitiş zamanı bir kez gönderilir, kalan süreyi her client hesaplar. `GameEvents.OnOrder...` olayları sadece server'da çalışır | ✅ |
| Faz geçişleri | **Server** | NetworkVariable<GameState> | Senkronize timer | ✅ |
| Envanter | **Server** | NetworkVariable | Server doğrular | ⬜ |
| Kasa (safe) | **Server** | NetworkVariable<int> | `EconomyManager` gecelik sınırı tutar, `PlayerHeist` süreyi, mesafeyi ve fazı denetler | ✅ |
| Düşen para | **Server** | NetworkObject + NetworkVariable<int> | `DroppedMoney`, toplayanı server mesafeyle bulur | ✅ |
| Takım atama | **Server** | NetworkList<ulong> | Server belirler. Okuyanlar listeyi değil, tekrarsız yerel kopyayı kullanır | ✅ |
| Spawn/Respawn | **Server** | Server spawn, respawn'da owner'a RPC | Yeri ve zamanı server seçer, owner ışınlar | ✅ |

---

## 6. Input Action Maps

**Bugün kodda:** ✅ `Assets/InputSystem_Actions.inputactions` içinde iki map var: `Player` ve `UI`. Kod `Player` map'inden Move (WASD), Sprint (Shift), Jump (Space), Interact (E), Drop (Q), Attack (sol tık) ve Reload (R) kullanır. Faz geçişinde map değişmez.

⬜ `DayPhase` ve `NightPhase` map'leri ile aradaki geçiş hedef tasarımdır (Aşama 2):

```
Input Actions Asset:
├── DayPhase (Action Map)
│   ├── Move          → WASD / Left Stick       (Vector2)
│   ├── Interact      → E / South Button        (Button)
│   ├── Jump          → Space / West Button      (Button)
│   ├── Drop          → Q / East Button          (Button)
│   ├── Sprint        → Shift / Left Trigger     (Button)
│   └── Pause         → Escape / Start           (Button)
│
├── NightPhase (Action Map)
│   ├── Move          → WASD / Left Stick       (Vector2)
│   ├── Look          → Mouse Delta / Right Stick (Vector2)
│   ├── Shoot         → Mouse Left / Right Trigger (Button)
│   ├── Aim           → Mouse Right / Left Trigger (Button)
│   ├── Reload        → R / West Button          (Button)
│   ├── Jump          → Space / South Button     (Button)
│   ├── Sprint        → Shift / Left Stick Press  (Button)
│   ├── WeaponSwitch  → Scroll / D-Pad           (Value)
│   └── Pause         → Escape / Start           (Button)
│
└── UI (Action Map)
    ├── Navigate      → Arrow Keys / D-Pad      (Vector2)
    ├── Submit        → Enter / South Button     (Button)
    ├── Cancel        → Escape / East Button     (Button)
    └── Point         → Mouse Position           (Vector2)
```

**Faz geçişinde (⬜ hedef):**
```csharp
// GameEvents.OnGameStateChanged ile faz değiştiğinde:
InputSystem.actions.FindActionMap("DayPhase").Disable();
InputSystem.actions.FindActionMap("NightPhase").Enable();
Cursor.lockState = CursorLockMode.Locked; // Gece: mouse look. ✅ Bugün CameraManager yapıyor
```

---

## 7. Sahne Mimarisi

İşaretsiz satırlar sahnede mevcuttur, ⬜ satırlar hedeftir. `Tests/` sahneleri build'e girmez.

```
KARAR: 2 sahne (basit)

MainMenu.unity
├── NetworkManager (DontDestroyOnLoad)
├── NetworkServices (DontDestroyOnLoad — LobbyManager + RelayManager)
├── SceneController (DontDestroyOnLoad)
├── ⬜ ConnectionManager (DontDestroyOnLoad)
├── LoadingScreen (DontDestroyOnLoad)
├── EventSystem
└── Canvas (MainMenu + Lobby UI panels)

Game.unity (NetworkManager.SceneManager ile yüklenir)
├── Managers
│   ├── GameManager
│   ├── TeamManager
│   ├── PlayerSpawnManager
│   ├── EconomyManager
│   ├── LightingManager
│   ├── CameraManager
│   │   ├── DayCamera (CinemachineCamera — top down, takımın DayViewpoint noktasında sabit)
│   │   └── NightCamera (CinemachineCamera — 3rd person, gündüz düşük priority)
│   └── ✅ ReputationManager
├── RecipeDatabase
├── Directional Light (gündüz warm/bright, gece cool/dark — LightingManager)
├── Environment
│   ├── Ground
│   ├── Restaurant_TeamA
│   │   ├── CookingStation_Oven, CookingStation_Grill
│   │   ├── Tomato, Cheese, Dough, Meat (malzeme kaynakları)
│   │   ├── ServingCounter
│   │   ├── Table_0, Table_1, Table_2 (her birinde iki Seat)
│   │   ├── Vault
│   │   └── ⬜ Freezer
│   ├── Restaurant_TeamB
│   │   └── (aynı yapı)
│   ├── ⬜ Shops (ortada, her iki takımın erişebildiği)
│   ├── NightArena (duvarlar, sokak, siperler; `NightArenaLayout.asset`'ten üretilen prefab)
│   ├── Terrace_TeamA, Terrace_TeamB (zemin, saksılar, gece yanan 4 fener)
│   └── Street (sokak taşı ve fenerler)
├── SpawnPoints
│   ├── TeamA (TeamA_Spawn0-4)
│   └── TeamB (TeamB_Spawn0-4)
├── EventSystem
├── GameCanvas (DayPhaseHUD, tarif seçim paneli, MatchHud, NightHud, MatchEndScreen)
└── CustomerSpawner (Managers altında, gündüz fazında aktif)
```

---

## 8. Faz Geçiş Akışı

**Bugün kodda:** ✅ Bekleme, geri sayım, gündüz, geçiş, gece ve yeni round döngüsü çalışır. Süreler `PhaseSettings.asset` içindedir: geri sayım 5, gündüz 120, geçiş 3, gece 60 saniye.

- Host `Game` sahnesini yükleyince Relay kodu lobiye yazılır ve **lobi kilitlenir**. Maç başladıktan sonra kimse katılamaz.
- Client host'a bağlanamazsa yeniden dener. Denemeler biterse veya oyuncu Cancel'a basarsa lobiden çıkıp ana menüye döner.
- Oyun kapanırken önce lobiden çıkılır (en fazla 2 saniye beklenir). Çöken oyuncu lobide üye olarak kalır, aynı kodla geri girebilir.
- Host, lobideki herkesin yüklenmesini **en fazla 30 saniye** bekler. Süre dolunca en az 2 oyuncuyla başlar.
- Geri sayımda oyuncu sayısı 2'nin altına düşerse veya bir takımda kimse kalmazsa sayım iptal olur, beklemeye dönülür.
- Geri sayımda çöken oyuncu ancak yaklaşık 10 saniye sonra fark edilir. Bu yüzden ilk günün ilk **15 saniyesinde** (`restartWithin`) bir takım boşalırsa, hiç servis yapılmadıysa ve en az `minPlayersToStart` oyuncu kaldıysa gündüz temizlenir ve beklemeye dönülür. Daha az oyuncu kaldıysa gündüz sürer ve `emptyTeamTimeout` sonunda kalan takım kazanır.
- Beklerken bir takım boşsa ve diğerinde en az iki kişi varsa sunucu son katılanları boş takıma geçirir (fark en fazla bir kişi kalır), herkese bildirir ve sayım yeniden başlar.
- İlk günden önce oyuncu yetmiyorsa ve **60 saniye** (`giveUpWaitingAfter`) kimse gelmezse host oturumu kapatır. Herkes menüde nedenini okur.
- Maç normal bitince herkes aynı lobi odasına döner: host kilidi açar, eski relay kodunu siler ve lobideki maç numarasını artırır. "Hazır" işareti maç numarasını taşır, yani eski maçtan kalan işaret sayılmaz.
- Maçtan **20 saniyede** (`memberReturnTimeout`) dönmeyen üyeyi host odadan çıkarır. Host en az bir sinyal verdikten sonra **45 saniye** (`hostSilenceTimeout`) susarsa oda kapanır, oyuncular nedenini okur. Host'un 15 saniyede bir gönderdiği sinyal gerçek zamanla sayılır, yani penceresi gizliyken de zamanında gider.
- Oyun penceresi önde değilken VSync kapanır ve kare hızı en fazla 60 olur (`GameOptions.asset`, `backgroundFrameRate`). VSync açık kalsaydı gizli bir Mac penceresinde bütün saatler, yani host'ta herkesin maçı, gerçek hızın üçte birine düşerdi.
- Host kaybı, başlayamayan maç ve menüden çıkış ana menüye götürür ve lobiden çıkarır.
- Gündüz bitince eller, istasyonlar ve servis tezgahı boşaltılır, müşteriler gider.
- Gece bitince maç bitmediyse round sonu ekranı olmadan doğrudan yeni gündüz başlar. Kazanma kuralları `MatchSettings.asset` içindedir.

Aşağıdaki akış hedef tasarımdır. ⬜ satırlar henüz kodda yok.

```
ROUND DÖNGÜSÜ:

[Oyun Başlangıcı]
       │
       ▼
┌──────────────────┐
│ WaitingForPlayers │ ← lobideki herkes, en az 2 oyuncu
│                  │
│ Oyuncular spawn  │
│ Takım ataması    │
└────────┬─────────┘
         │ (yeterli oyuncu + 5 sn geri sayım)
         ▼
┌──────────────────┐
│    GÜNDÜZ FAZI   │ ← ~120 saniye (ayarlanabilir)
│                  │
│ • Top-down kamera │
│ • Yemek pişir     │
│ • Müşteri servis  │ ⬜
│ • Alışveriş       │ ⬜
│ • Para kazan      │ ⬜
│                   │
│ [TIMER: 2:00 ▼]  │
└────────┬─────────┘
         │ (timer bitti)
         ▼
┌──────────────────┐
│   GEÇİŞ ANI     │ ← 3 saniye
│                  │
│ • Kamera geçişi   │  (top-down → 3rd person)
│ • Input map swap  │  (DayPhase → NightPhase) ⬜
│ • Lighting geçişi │  (bright → dark)
│ • Cursor lock     │
│ • Silah equip     │ ✅
│ • Müşteriler çıkar│ ⬜
│ • UI swap         │  (restoran HUD → combat HUD) ✅
└────────┬─────────┘
         │
         ▼
┌──────────────────┐
│     GECE FAZI    │ ← ~60 saniye (ayarlanabilir)
│                  │
│ • 3rd person cam  │
│ • PvP savaş       │ ✅
│ • Düşman kasasını  │ ✅
│   soy             │
│ • Kendi kasanı     │ ⬜
│   koru            │
│                   │
│ [TIMER: 1:00 ▼]  │
└────────┬─────────┘
         │ (timer bitti ✅)
         ▼
┌──────────────────┐
│   ROUND SONU     │ ← ~5 saniye ⬜ tamamı hedef (Aşama 4)
│                  │
│ • Skor tablosu    │
│ • İtibar güncel.  │
│ • Silahlar sıfır. │
│ • HP full reset   │
│ • Kazanma kontrol │
│                   │
│  Kazanan var mı?  │
│  ├─ Hayır → ──────┘ (yeni round → Gündüz Fazı)
│  └─ Evet → GameOver
└──────────────────┘
```

---

## 9. Yol Haritası

Yapılacak işler, sıraları ve bitiş kriterleri: [DEVELOPMENT_ROADMAP.md](Documentation/DEVELOPMENT_ROADMAP.md).

---

## 10. Kodlama Kuralları

### Naming Conventions
- **Sınıflar:** PascalCase (`GameManager`, `CookingStation`)
- **Public alanlar:** camelCase (`moveSpeed`, `maxHealth`)
- **Private alanlar:** camelCase (`currentHealth`, `isGrounded`)
- **NetworkVariable:** PascalCase (`Health`, `CurrentState`)
- **RPC:** PascalCase + `Rpc` suffix (`ShootRpc`, `TakeDamageRpc`)
- **Events:** On + PastTense (`OnDamaged`, `OnPhaseChanged`)
- **SO asset'ler:** Prefix_Name (`Recipe_Pasta`, `Weapon_Pistol`). Mevcut asset'lerde önek yok (`Pizza`, `Burger`, `Tomato`)

### Network Kuralları
1. Tüm state-değiştiren logic `IsServer` kontrolü arkasında
2. Client sadece RPC ile input gönderir, direkt state değiştirmez (hareket hariç)
3. NetworkVariable'larda `OnValueChanged` ile UI güncelle
4. RPC method'larda `Rpc` suffix zorunlu (yeni unified `[Rpc]` attribute)
5. `OnNetworkSpawn` içinde initialize, `OnNetworkDespawn` içinde cleanup
6. Rate limiting: Her frame RPC çağrısı yapma, throttle kullan

### Genel Kurallar
1. Her script tek sorumluluk (Single Responsibility)
2. ScriptableObject ile data-driven design
3. Event-driven communication (tight coupling'den kaçın)
4. Magic number kullanma, SerializeField ile Inspector'dan ayarla
5. Debug.Log'larda `[ClassName]` prefix kullan

### Assembly'ler ve Testler
- Oyun kodu `RistoranteRumble` assembly'sindedir (`Assets/Scripts/RistoranteRumble.asmdef`). Yeni bir paket kullanan kod için referans oraya eklenir.
- Testler `Assets/Tests/EditMode` ve `Assets/Tests/PlayMode` altındadır. Unity'de Test Runner penceresinden çalışır.
- CI her PR'da proje kontrolünü, derlemeyi ve testleri çalıştırır. Sadece doküman değişen PR'larda Unity adımları atlanır. Branch ve build akışı: [docs/CI.md](../docs/CI.md).
- PR açmadan önce `python3 tools/check_project.py` çalıştır.

---

## 11. Risk ve Dikkat Noktaları

| Risk | Etki | Çözüm |
|------|------|-------|
| Çift kamera sistemi karmaşıklığı | Yüksek | Cinemachine priority swap ✅, gece kontrolü Aşama 2'de prototiplenir |
| Gece fazı shooter feel | Yüksek | 3rd person controller erken prototiple (Aşama 2) |
| 10 oyuncu + çok sayıda NetworkObject | Orta | Object pooling, interest management |
| Müşteri NPC pathfinding | Orta | Basit NavMesh, waypoint sistemi |
| Faz geçişi smoothness | Orta | Transition state, coroutine ile staged geçiş |
| Balance (ekonomi + combat) | Yüksek | SO-driven değerler, kolay tuning, playtest |
| Host-mode advantage | Düşük | Casual oyun, kabul edilebilir |
| Scope creep | Yüksek | Her aşamayı bitiş kriteriyle kapat, sonra polish (Aşama 5) |

---

## 12. İlgili Dokümanlar

| Doküman | İçerik |
|---------|--------|
| [PROJECT_ARCHITECTURE.md](PROJECT_ARCHITECTURE.md) | Oyun tasarım detayları (GDD): ekonomi, itibar sistemi, sahte müşteri akışı, kazanma koşulu, sınıf bonusları |
| [DEVELOPMENT_ROADMAP.md](Documentation/DEVELOPMENT_ROADMAP.md) | Yapılacak işler, sıraları ve bitiş kriterleri |
| [docs/CI.md](../docs/CI.md) | Branch akışı, CI, build ve yayın |
| [README.md](../README.md) | Çalışan ve eksik özellikler, projeyi çalıştırma |

---

## 13. Mevcut Codebase Durumu

Ayrı bir dosya envanteri tutulmaz, çünkü hızla eskir. Güncel durum için `Assets/Scripts` klasörüne, çalışan ve eksik özellikler için [README.md](../README.md)'ye bak. Bu dokümanda ⬜ ile işaretli her şey hedef tasarımdır.

---

*Bu döküman projenin teknik omurgasıdır. Geliştirme sürecinde güncellenir.*