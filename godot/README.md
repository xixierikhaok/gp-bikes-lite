# GP Bikes Lite — Godot Engine version

Versi **Godot 4** dari GP Bikes Lite: balapan motor bergaya MotoGP di
Sirkuit Portimão (Autódromo Internacional do Algarve), semuanya dibangun
dari kode tanpa aset eksternal. Port 1:1 dari versi Unity (`../Assets/`,
dipertahankan sebagai referensi) — fisika, lintasan, UI, audio, kamera,
input, dan gaya berkenda semuanya sama.

## Cara menjalankan

1. Install **Godot 4.3+** (versi standar, bukan .NET): https://godotengine.org/download
2. Buka Godot → **Import** → pilih folder `godot/` ini (atau file `godot/project.godot`).
3. Tekan **F5** (Run Project) — lintasan, motor, dan UI dibuat saat runtime.

Dari terminal:

```bash
godot --path godot          # jalankan game
godot -e --path godot       # buka editor
```

## Ekspor Android (APK)

### A. Lewat GitHub Actions (tanpa install apa pun) ← paling gampang

1. Buka repo ini di GitHub → tab **Actions** → workflow **Godot Android APK**.
2. Klik **Run workflow** → pilih branch → **Run workflow**.
3. Tunggu ±5–10 menit, lalu unduh artifact **GPBikesLite-Portimao-debug-apk**
   (isinya `GPBikesLite.apk`).
4. Salin APK ke HP Android lalu install (boleh "unknown source").
   Push ke `main` atau tag `v*` juga otomatis membuild APK.

> APK hasil CI **debug-signed** — aman untuk dipasang sendiri.
> Kalau mau rilis ke Play Store nanti, APK perlu release-signing.

### B. Lewat Godot Editor di PC

1. Editor → **Editor → Manage Export Templates** → Download & Install.
2. **Project → Export…** → preset **Android** sudah disiapkan
   (`com.gpbikeslite.portimao`, ARM64, landscape).
3. Klik **Export Project** (atau Export All) → `build/GPBikesLite.apk`.
   Godot menyiapkan *gradle build template* otomatis saat ekspor
   (butuh JDK 17 + Android SDK terpasang).
4. Salin APK ke HP Android (min. Android 7.0 / ARM64) lalu install.

## Kontrol

| Aksi | Keyboard | Gamepad | Sentuh |
|---|---|---|---|
| Gas | W / ↑ | RT / RB | Slider THROTTLE (kanan) |
| Rem (gabungan) | S / ↓ | LT / LB | Tombol BRAKE |
| Rem depan | Space | — | — |
| Rem belakang | Ctrl | — | Tombol REAR |
| Miring (lean) | A/D atau ←/→ | Left stick X | ◀ LEAN / LEAN ▶ |
| Gantung badan (hang) | Q/E, tahan Shift | — | Tombol HANG OFF |
| Gigi manual | `,` turun / `.` naik | — | — |
| Kamera | C | A | Tombol CAM |
| Reset ke lintasan | R | B | Tombol RESET |
| Pause | Esc / P | — | Tombol ❚❚ |

## Struktur

```
godot/
  project.godot            konfigurasi engine (1920x1080, landscape, 50 Hz fisika)
  scenes/main.tscn         scene bootstrap (GameManager mengisi semuanya saat runtime)
  scripts/
    core/
      compat.gd            konversi koordinat Unity(kiri) -> Godot(kanan)
      game_manager.gd      orkestrasi sesi, lap/sector, crash/reset, telemetri
      game_settings.gd     pengaturan pemain
    bike/
      motorcycle_physics.gd  model fisika motor (friction ellipse, lean, crash)
      bike_builder.gd        motor MotoGP prosedural + rider
      bike_model.gd          referensi node model
    track/
      track_surface.gd       centerline Portimao 4.592 km (1200 sampel)
      portimao_track_builder.gd  aspal, kerb, gravel, terrain, gedung, lampu
      mesh_builder.gd        pembuat geometry merged
      texture_factory.gd     tekstur prosedural (aspal, kerb, crowd, camo...)
    riding_styles/
      riding_styles.gd       6 gaya berkenda + 6 livery
    input/
      rider_input.gd         keyboard/gamepad/sentuh dengan smoothing
      touch_controls.gd      kontrol layar sentuh multitouch
    camera/
      race_camera.gd         Chase / Cockpit / TV
    ui/
      game_ui.gd             menu utama + pause
      hud_view.gd            HUD balapan + minimap
    audio/
      engine_audio.gd        suara mesin/angin/ban prosedural (AudioStreamWAV)
```

## Catatan teknis porting

- Semua simulasi (fisika & lintasan) berjalan di ruang koordinat gaya-Unity
  (+Z maju); konversi ke ruang Godot (−Z maju) hanya di batas render via
  `scripts/core/compat.gd` (`u2g`, `mirror_basis`, `front_basis`).
- Mesh buatan sendiri membalik urutan winding saat konversi (Unity CW-front
  → Godot CCW-front) sehingga semua permukaan menghadap ke arah yang sama.
- Fisika 50 Hz (4 substep) seperti `Time.fixedDeltaTime` Unity.
- Mesh geometry di root fisika diberi yaw/pitch/roll penuh pada node Chassis
  (versi Unity memberi yaw dobel pada root + chassis; di sini diperbaiki).
- Teks dunia (Unity TextMesh) memakai `Label3D`, sky dome memakai
  `ProceduralSkyMaterial`, pause memakai `get_tree().paused`.
