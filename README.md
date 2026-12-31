# GP Bikes Lite — Portimão

Game simulasi balap motor ala **GP Bikes** di sirkuit **Portimão**
(Autódromo Internacional do Algarve, 4,592 km). Semua konten (sirkuit,
motor, rider, UI, suara) dibangun **prosedural dari code** — tidak ada
aset eksternal.

## ⚠️ ENGINE GANTI KE GODOT

Engine-nya **sudah diganti dari Unity ke Godot 4** (Unity sulit dipakai).
Versi Godot ada di folder **`godot/`** — fisika, sirkuit, UI, audio,
kamera, dan gaya berkenda diporting 1:1 ke GDScript. Lihat
**[godot/README.md](godot/README.md)** untuk cara menjalankan dan ekspor
Android APK.

- Buka `godot/` di Godot 4.3+ → tekan F5 untuk main.
- **Build APK tanpa install Godot**: tab GitHub **Actions → Godot Android APK
  → Run workflow** → unduh artifact `GPBikesLite-Portimao-debug-apk`.
- CI: `.github/workflows/build-godot.yml` (syntax check GDScript),
  `.github/workflows/build-godot-apk.yml` (build APK Android).
- Folder Unity di bawah **dipertahankan sebagai referensi** saja.

---

# Versi lama: Portimão (Unity / Android APK)

Game simulasi balap motor ala **GP Bikes** di **Unity Engine**, yang
output finalnya **APK Android**. Semua konten (sirkuit, motor, rider,
UI, suara) dibangun **prosedural dari code** — tidak ada aset eksternal,
jadi project ini tinggal dibuka di Unity lalu **Build APK**.

> Catatan soal ukuran: game ini **sengaja tidak di-padding sampai 500 MB**.
> File 500 MB paksa isinya sampah dan bikin HP lemot / upload berat.
> Kualitasnya datang dari physics + sirkuit 4,592 km yang akurat, bukan
> dari ukuran file. APK hasil build IL2CPP/ARM64 biasanya puluhan MB dan
> tetap detail. Kalau nanti mau nambah konten (motor/sirkuit lain),
> tinggal tambah data prosedural atau file asset biasa.

## Cara membuka & membuat APK (paling penting)

Yang dibutuhkan di PC kamu:

1. **Unity Hub** + **Unity 2022.3.62f1 (LTS)** — install lewat Unity Hub:
   *Installs → Add → 2022.3.62f1*, centang modul:
   **Android Build Support**, **Android SDK & NDK Tools**, **OpenJDK**.
2. Buka folder project ini di Unity Hub: **Open → pilih folder repo**.
   Tunggu import selesai (pertama kali agak lama).
3. Di Unity Editor, klik menu:
   **`GP Bikes Lite → 1. Setup Scene (Portimao)`**
   Ini membuat scene `Assets/GPBikesLite/Scenes/Portimao.unity`.
4. Klik **`GP Bikes Lite → 3. Build APK`**
   APK jadi di folder `build/GPBikesLite.apk`
   (application id `com.gpbikeslite.portimao`, IL2CPP, ARM64, landscape,
   minimum Android 7.0 / API 24).
5. Salin APK ke HP Android, install, main. **Landscape** ya.

Atau mau langsung dari GitHub Actions (tanpa PC Unity)?
Workflow `.github/workflows/build-apk.yml` sudah siap — tinggal isi
secret lisensi Unity (`UNITY_LICENSE` dkk., lihat game-ci docs),
lalu jalankan manual dari tab **Actions → Build Android APK (Unity)**,
APK terunduh sebagai artifact.

> Mau coba dulu di Editor? Setelah *Setup Scene*, tekan **Play**.
> Sirkuit Portimão + motor akan ter-build otomatis di frame pertama
> (1–3 detik), lalu menu utama muncul.

## Gamenya isinya apa

### Sirkuit — Autódromo Internacional do Algarve (Portimao)
Layout sepeda motor asli: **4.592 km, 15 corner (6 kiri / 9 kanan), clockwise**,
elevasi ala *Algarve rollercoaster* (±40 m, tanjakan sampai 6,2% dan
turunan sampai 12%):

- Straight utama 970 m → **T1 blind downhill braking** (aduh)
- T3 Lagos hairpin, T5 hairpin, T8 Samsung
- T10/T11 Portimão uphill dengan blind crest, T13 blind crest,
  T15 Galp — final descent ke straight
- Kerb merah-putih di corner, run-off, gravel trap, garis start + grid,
  pit building, grandstand, gantry start (`PORTIMAO`), papan iklan,
  tyre stacks, marshal corner boards, floodlights, terrain kering khas
  Algarve, sampai laut di kejauhan selatan

Physics sirkuitnya sadar elevasi: beban ban berkurang di atas crest
(bisa **airborne** kalau terlalu kencang!), grip hilang di gravel/run-off,
dan ada **garis ideal/rubber build-up** seperti GP Bikes.

### Motor — MotoGP prototype, Valencia-test aero bike
Default: **Valencia Test Prototype** hitam camo, sayap depan bertumpuk
+ endplate, tail winglets, fairing panjang era aero modern. Bisa ganti:

| Livery | # | Pembalap |
|---|---|---|
| Valencia Test Prototype (camo) | 01 | Test Rider |
| Ducati Lenovo GP25 | 63 | Bagnaia |
| KTM Factory RC16 | 33 | Binder |
| Aprilia RS-GP25 | 72 | Bezzecchi |
| Monster Yamaha M1 | 20 | Quartararo |
| Honda HRC RC213V | 36 | Mir |

Motor + rider (leathers, helm, visor, knee/elbow slider, aero hump)
dibangun prosedural dan **beranimasi sesuai riding**: hang-off,
condong ke depan saat braking, kepala menoleh ke apex, ban berputar,
fork counter-steer.

### Physics ala GP Bikes (bukan arcade)
Di `MotorcyclePhysics.cs` — custom model tabrakan ban kompleks:

- **Friction ellipse** per axle: throttle + lean bersamaan berebut traksi
- Load transfer: akselerasi = squat, braking = dive, ditambah
  downforce sayap + beban hilang di crest
- Lean dynamics pendulum: **counter-steering** buat masuk corner,
  hang-off menggeser COM (lean motor bisa lebih kecil, corner speed naik)
- Kegagalan yang muncul alami: **front tuck** (trail-brake berlebihan),
  **wheelspin**, **backing-it-in** saat downshift/engine-brake/rear-brake,
  **high-side** kalau slide besar snap balik, low-side lewat batas ban,
  wheelie & stoppie
- Gearbox 6-speed + auto-clutch, RPM realistis MotoGP (~14.200 redline),
  engine braking, traction control, brake bias F/R
- Ban: temperatur F/R, compound Soft/Medium/Hard, **marbles** di luar
  garis ideal, kotoran habis dari gravel, rubber build-up tiap lap, aus ban
- **Telemetry CSV** bisa di-export dari pause menu (fitur khas GP Bikes)

### Riding style (macam-macam gaya berkendara)
Pilih di menu / ganti langsung saat pause — tiap style mengubah
parameter physics + posisi rider:

1. **Valencia Test** — seimbang, rapi, khas test rider prototype
2. **Marc Márquez Style** — elbow-out, braking super telat, hang-off
   maksimal, doyan slide belakang masuk corner
3. **Valentino Rossi Style** — flowing, line lebar, roll-on halus
4. **Jorge Lorenzo Style** — corner-speed presisi, lean maksimal, minim slide
5. **Quartararo Style** — stop-and-turn, rem depan brutal, rotasi tajam
6. **Bagnaia Style** — stabilitas Ducati, squat holeshot, drive rear-anchored

Setup manual juga ada: compound ban, **TC 0–3**, **engine braking 0–2**,
**brake bias**, manual gears.

## Kontrol

**Keyboard (Editor/PC)**

| Tombol | Fungsi |
|---|---|
| `W` / `↑` | Throttle |
| `S` / `↓` | Service brake (dibagi bias F/R) |
| `Space` | Front brake saja |
| `Ctrl` | Rear brake saja |
| `A` / `D` (atau `←`/`→`) | Lean motor kiri/kanan |
| `Q` / `E` | Rider hang-off kiri/kanan |
| `Shift` | Hang-off ekstra |
| `,` / `.` | Downshift / upshift (mode manual gears) |
| `C` | Ganti kamera: Chase → Cockpit → TV |
| `R` | Reset ke lintasan |
| `Esc` / `P` | Pause |

**Android (touch UI, landscape otomatis muncul):**
tombol **LEAN ◀ ▶**, **HANG OFF**, slider vertikal **THROTTLE** (geser
jari), **BRAKE**, **REAR**, **CAM**, **RESET**, **❚❚ pause**.

## Kamera
- **Chase** — dari belakang, FOV melebar mengikuti kecepatan
- **Cockpit** — onboard di kepala rider (FPV ala GP Bikes)
- **TV** — kamera broadcast di sisi lintasan yang mem-pan mengikuti motor

## Struktur project

```
Assets/GPBikesLite/
  Scenes/            (dibuat oleh menu Setup Scene)
  Scripts/
    Core/            GameManager, MeshBuilder + TextureFactory (prosedural)
    Track/           PortimaoTrackBuilder (sirkuit+scenery), TrackSurface (spline 4.592km)
    Bike/            BikeBuilder (MotoGP+rider), MotorcyclePhysics (mesin physics)
    RidingStyles/    6 riding style + 6 livery
    Input/           RiderInput (keyboard/gamepad/touch), TouchControls (UI Android)
    Camera/          RaceCamera (chase/cockpit/TV)
    Audio/           EngineAudio (suara mesin/wind/skid prosedural, tanpa file audio)
    UI/              GameUI (menu utama, HUD dash+minimap, pause)
    Editor/          SetupAndBuild — menu Setup Scene / Configure Android / Build APK
```

Unity version target: **2022.3.62f1 LTS** (manifest + ProjectVersion
sudah diset). Input memakai sistem lama + uGUI supaya **tidak perlu**
setup Input System — BuildHelper mengatur Player Settings Android-nya.

## Troubleshooting singkat

- *Build APK gagal / Android SDK not found* → install modul
  **Android Build Support + SDK & NDK Tools + OpenJDK** di Unity Hub.
- *Game hitam / sirkuit belum muncul* → pastikan sudah klik
  **Setup Scene** lalu tekan Play **di scene Portimao** (bukan scene kosong).
  Di scene kosong pun ada bootstrap yang membuat sesi otomatis.
- *Keyboard tidak berfungsi* → Player Settings → Active Input Handling
  harus **Both** (sudah diset otomatis oleh menu Configure Android).
- *Touch UI tidak muncul di HP* → aktifkan toggle **TOUCH UI** di menu/pause.
- *Crash saat pertama jalan* → laporkan stack trace dari Console;
  physics/track sengaja dibuat tanpa dependensi eksternal supaya mudah di-debug.

---

Dibuat dengan Unity. Selamat ngebut di Portimão — hormati blind crest T1!
