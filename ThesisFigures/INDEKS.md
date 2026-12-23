# Indeks tangkapan layar Bab 4.1

Berisi 134 gambar dari proyek `quadplane-vr-trainer` (Unity 6000.3.29f1). Tanda ★ menandai gambar yang paling berguna untuk buku.

## 4.1.1 Setup Proyek VR

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Package Manager - Universal RP.png](<4.1.1 Setup Proyek VR/01 Package Manager - Universal RP.png>) | _Package_ Universal RP pada _Package Manager_ | Slot buku: `4.1a Package Universal RP.png` |
| ★ [02 Package Manager - OpenXR Plugin.png](<4.1.1 Setup Proyek VR/02 Package Manager - OpenXR Plugin.png>) | _Package_ OpenXR Plugin pada _Package Manager_ | Slot buku: `4.1b Package OpenXR.png` |
| ★ [03 Package Manager - XR Interaction Toolkit.png](<4.1.1 Setup Proyek VR/03 Package Manager - XR Interaction Toolkit.png>) | _Package_ XR Interaction Toolkit pada _Package Manager_ | Slot buku: `4.1c Package XR Interaction Toolkit.png` |
| ★ [04 Package Manager - Input System.png](<4.1.1 Setup Proyek VR/04 Package Manager - Input System.png>) | _Package_ Input System pada _Package Manager_ | Slot buku: `4.1d Package Input System.png` |
| ★ [05 Package Manager - Unity UI (TextMesh Pro).png](<4.1.1 Setup Proyek VR/05 Package Manager - Unity UI (TextMesh Pro).png>) | _Package_ Unity UI (TextMesh Pro) pada _Package Manager_ | Slot buku: `4.1e Package Unity UI.png` |
| ★ [06 Package Manager - glTFast.png](<4.1.1 Setup Proyek VR/06 Package Manager - glTFast.png>) | _Package_ glTFast pada _Package Manager_ | Slot buku: `4.1f Package glTFast.png` |
| ★ [07 Project Settings - XR Plug-in Management.png](<4.1.1 Setup Proyek VR/07 Project Settings - XR Plug-in Management.png>) | Pengaturan XR Plug-in Management pada _Project Settings_ |  |
| ★ [08 Project Settings - OpenXR.png](<4.1.1 Setup Proyek VR/08 Project Settings - OpenXR.png>) | Pengaturan OpenXR pada _Project Settings_ |  |
| [09 Project Settings - Player.png](<4.1.1 Setup Proyek VR/09 Project Settings - Player.png>) | Pengaturan Player pada _Project Settings_ |  |
| [10 Project Settings - Graphics (URP).png](<4.1.1 Setup Proyek VR/10 Project Settings - Graphics (URP).png>) | Pengaturan Graphics (URP) pada _Project Settings_ |  |
| [11 Build Profiles - Windows.png](<4.1.1 Setup Proyek VR/11 Build Profiles - Windows.png>) | Target _build_ Windows pada _Build Profiles_ |  |
| [12 Hierarchy - XR Origin (XR Rig).png](<4.1.1 Setup Proyek VR/12 Hierarchy - XR Origin (XR Rig).png>) | Susunan objek XR Origin (XR Rig) pada _Hierarchy_ |  |
| ★ [13 Inspector - XR Origin (XR Rig).png](<4.1.1 Setup Proyek VR/13 Inspector - XR Origin (XR Rig).png>) | Komponen XR Origin (XR Rig) pada _Inspector_ |  |
| [14 Inspector - FpsLogger.png](<4.1.1 Setup Proyek VR/14 Inspector - FpsLogger.png>) | Komponen FpsLogger pada _Inspector_ |  |

## 4.1.2 Struktur Scene dan Level

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Project - Scene Level.png](<4.1.2 Struktur Scene dan Level/01 Project - Scene Level.png>) | Scene Level pada jendela _Project_ |  |
| [02 Hierarchy - Level3.png](<4.1.2 Struktur Scene dan Level/02 Hierarchy - Level3.png>) | Susunan objek Level3 pada _Hierarchy_ |  |
| ★ [03 Hierarchy - Level3 (Field dan SitlHome dibuka).png](<4.1.2 Struktur Scene dan Level/03 Hierarchy - Level3 (Field dan SitlHome dibuka).png>) | Susunan objek Level3 (Field dan SitlHome dibuka) pada _Hierarchy_ |  |
| ★ [04 Editor - Scene Level3 dengan objek Training.png](<4.1.2 Struktur Scene dan Level/04 Editor - Scene Level3 dengan objek Training.png>) | Tampilan Scene Level3 dengan objek Training pada Unity Editor |  |
| [05 Inspector - LevelSession (Level3).png](<4.1.2 Struktur Scene dan Level/05 Inspector - LevelSession (Level3).png>) | Komponen LevelSession (Level3) pada _Inspector_ |  |
| [06 Inspector - Training (seluruh komponen).png](<4.1.2 Struktur Scene dan Level/06 Inspector - Training (seluruh komponen).png>) | Komponen Training (seluruh komponen) pada _Inspector_ |  |
| [07 Inspector - MavDebugPanel.png](<4.1.2 Struktur Scene dan Level/07 Inspector - MavDebugPanel.png>) | Komponen MavDebugPanel pada _Inspector_ |  |
| [08 Inspector - LevelSession (Mission).png](<4.1.2 Struktur Scene dan Level/08 Inspector - LevelSession (Mission).png>) | Komponen LevelSession (Mission) pada _Inspector_ |  |
| [09 Project - Folder Scripts.png](<4.1.2 Struktur Scene dan Level/09 Project - Folder Scripts.png>) | Folder Scripts pada jendela _Project_ |  |
| [10 Project - Folder Scripts Training.png](<4.1.2 Struktur Scene dan Level/10 Project - Folder Scripts Training.png>) | Folder Scripts Training pada jendela _Project_ |  |
| ★ [11 Hierarchy - Objek otomatis saat Play mode.png](<4.1.2 Struktur Scene dan Level/11 Hierarchy - Objek otomatis saat Play mode.png>) | Susunan objek Objek otomatis saat _Play mode_ pada _Hierarchy_ | Hanya `HandPanelButtons` dan `ControllerCaptions` yang berada di `DontDestroyOnLoad` |

## 4.1.3 SITL ArduPilot

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| [01 Inspector - SitlHome.png](<4.1.3 SITL ArduPilot/01 Inspector - SitlHome.png>) | Komponen SitlHome pada _Inspector_ |  |
| ★ [02 Terminal - SITL dan MAVProxy berjalan.png](<4.1.3 SITL ArduPilot/02 Terminal - SITL dan MAVProxy berjalan.png>) | SITL dan MAVProxy berjalan pada terminal | ArduPlane V4.8.0-dev (7250f9d4) |
| [03 Terminal - ArduPlane.png](<4.1.3 SITL ArduPilot/03 Terminal - ArduPlane.png>) | ArduPlane pada terminal |  |

## 4.1.4 Komunikasi MAVLink

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Inspector - MavLinkBridge.png](<4.1.4 Komunikasi MAVLink/01 Inspector - MavLinkBridge.png>) | Komponen MavLinkBridge pada _Inspector_ |  |
| [02 Editor - Objek Mavlink.png](<4.1.4 Komunikasi MAVLink/02 Editor - Objek Mavlink.png>) | Tampilan Objek Mavlink pada Unity Editor |  |
| [03 Project - Folder Scripts Mavlink.png](<4.1.4 Komunikasi MAVLink/03 Project - Folder Scripts Mavlink.png>) | Folder Scripts Mavlink pada jendela _Project_ |  |
| ★ [04 Panel Debug MAVLink saat terhubung SITL.png](<4.1.4 Komunikasi MAVLink/04 Panel Debug MAVLink saat terhubung SITL.png>) | Panel Debug MAVLink saat terhubung SITL | Data langsung dari SITL: ATT dan POS sekitar 50 Hz, badCRC 0, lost 0. _RC transmitter_ tidak terpasang saat pengambilan |
| [05 Editor - Play mode terhubung SITL.png](<4.1.4 Komunikasi MAVLink/05 Editor - Play mode terhubung SITL.png>) | Tampilan _Play mode_ terhubung SITL pada Unity Editor | Wahana menerima posisi dari SITL |

## 4.1.5 RC Transmitter

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| [02 Inspector - RcLink.png](<4.1.5 RC Transmitter/02 Inspector - RcLink.png>) | Komponen RcLink pada _Inspector_ |  |
| [04 Inspector - VirtualRadioPanel.png](<4.1.5 RC Transmitter/04 Inspector - VirtualRadioPanel.png>) | Komponen VirtualRadioPanel pada _Inspector_ |  |

## 4.1.6 Visualisasi Quadplane

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Hierarchy - Aircraft.png](<4.1.6 Visualisasi Quadplane/01 Hierarchy - Aircraft.png>) | Susunan objek Aircraft pada _Hierarchy_ |  |
| ★ [02 Editor - Objek Aircraft.png](<4.1.6 Visualisasi Quadplane/02 Editor - Objek Aircraft.png>) | Tampilan Objek Aircraft pada Unity Editor |  |
| ★ [03 Inspector - AircraftFollower.png](<4.1.6 Visualisasi Quadplane/03 Inspector - AircraftFollower.png>) | Komponen AircraftFollower pada _Inspector_ |  |
| [04 Inspector - AircraftAudio.png](<4.1.6 Visualisasi Quadplane/04 Inspector - AircraftAudio.png>) | Komponen AircraftAudio pada _Inspector_ |  |
| [05 Inspector - VisibilityAid.png](<4.1.6 Visualisasi Quadplane/05 Inspector - VisibilityAid.png>) | Komponen VisibilityAid pada _Inspector_ |  |
| ★ [06 Inspector - ControlSurface (aileron kiri).png](<4.1.6 Visualisasi Quadplane/06 Inspector - ControlSurface (aileron kiri).png>) | Komponen ControlSurface (aileron kiri) pada _Inspector_ |  |
| [07 Inspector - ControlSurface (elevator).png](<4.1.6 Visualisasi Quadplane/07 Inspector - ControlSurface (elevator).png>) | Komponen ControlSurface (elevator) pada _Inspector_ |  |
| ★ [08 Inspector - PropSpinner (motor 1).png](<4.1.6 Visualisasi Quadplane/08 Inspector - PropSpinner (motor 1).png>) | Komponen PropSpinner (motor 1) pada _Inspector_ |  |
| [09 Inspector - PropSpinner (pusher).png](<4.1.6 Visualisasi Quadplane/09 Inspector - PropSpinner (pusher).png>) | Komponen PropSpinner (pusher) pada _Inspector_ |  |
| [10 Inspector - BlobShadow.png](<4.1.6 Visualisasi Quadplane/10 Inspector - BlobShadow.png>) | Komponen BlobShadow pada _Inspector_ | Objek ini **nonaktif** di dalam _scene_ |
| [11 Inspector - Import Quadplane.glb (glTFast).png](<4.1.6 Visualisasi Quadplane/11 Inspector - Import Quadplane.glb (glTFast).png>) | Pengaturan impor Quadplane.glb (glTFast) pada _Inspector_ |  |

## 4.1.7 Lingkungan Virtual

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Scene View - Lapangan Terbang (Play mode).png](<4.1.7 Lingkungan Virtual/01 Scene View - Lapangan Terbang (Play mode).png>) | Lapangan Terbang (_Play mode_) pada _Scene View_ |  |
| [02 Hierarchy - Field.png](<4.1.7 Lingkungan Virtual/02 Hierarchy - Field.png>) | Susunan objek Field pada _Hierarchy_ |  |
| ★ [03 Editor - HangarStation.png](<4.1.7 Lingkungan Virtual/03 Editor - HangarStation.png>) | Tampilan HangarStation pada Unity Editor |  |
| ★ [04 Editor - Windsock (Play mode).png](<4.1.7 Lingkungan Virtual/04 Editor - Windsock (Play mode).png>) | Tampilan Windsock (_Play mode_) pada Unity Editor |  |
| [05 Editor - FlagPole.png](<4.1.7 Lingkungan Virtual/05 Editor - FlagPole.png>) | Tampilan FlagPole pada Unity Editor |  |
| [06 Editor - TreeLine (Play mode).png](<4.1.7 Lingkungan Virtual/06 Editor - TreeLine (Play mode).png>) | Tampilan TreeLine (_Play mode_) pada Unity Editor |  |
| [07 Editor - PilotStation.png](<4.1.7 Lingkungan Virtual/07 Editor - PilotStation.png>) | Tampilan PilotStation pada Unity Editor |  |
| [08 Inspector - HangarStation.png](<4.1.7 Lingkungan Virtual/08 Inspector - HangarStation.png>) | Komponen HangarStation pada _Inspector_ |  |
| [09 Inspector - WindsockModel.png](<4.1.7 Lingkungan Virtual/09 Inspector - WindsockModel.png>) | Komponen WindsockModel pada _Inspector_ | Nilai angin 0 |
| [10 Inspector - FlagPole.png](<4.1.7 Lingkungan Virtual/10 Inspector - FlagPole.png>) | Komponen FlagPole pada _Inspector_ |  |
| [11 Inspector - TreeLinePlacer.png](<4.1.7 Lingkungan Virtual/11 Inspector - TreeLinePlacer.png>) | Komponen TreeLinePlacer pada _Inspector_ |  |
| [12 Inspector - FieldColliders.png](<4.1.7 Lingkungan Virtual/12 Inspector - FieldColliders.png>) | Komponen FieldColliders pada _Inspector_ |  |
| [13 Inspector - PilotStationRecenter.png](<4.1.7 Lingkungan Virtual/13 Inspector - PilotStationRecenter.png>) | Komponen PilotStationRecenter pada _Inspector_ | Tombol pada Inspector diganti ke _grip_ kanan saat aplikasi berjalan |

## 4.1.8 Antarmuka Pengguna

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| [01 Inspector - UiTheme.png](<4.1.8 Antarmuka Pengguna/01 Inspector - UiTheme.png>) | Komponen UiTheme pada _Inspector_ |  |
| [02 Inspector - HomePage.png](<4.1.8 Antarmuka Pengguna/02 Inspector - HomePage.png>) | Komponen HomePage pada _Inspector_ |  |
| [03 Inspector - MainMenu.png](<4.1.8 Antarmuka Pengguna/03 Inspector - MainMenu.png>) | Komponen MainMenu pada _Inspector_ |  |
| [04 Inspector - FpvCamera.png](<4.1.8 Antarmuka Pengguna/04 Inspector - FpvCamera.png>) | Komponen FpvCamera pada _Inspector_ |  |
| [05 Inspector - FpvPanelControl.png](<4.1.8 Antarmuka Pengguna/05 Inspector - FpvPanelControl.png>) | Komponen FpvPanelControl pada _Inspector_ |  |
| [06 Inspector - FpvHud.png](<4.1.8 Antarmuka Pengguna/06 Inspector - FpvHud.png>) | Komponen FpvHud pada _Inspector_ |  |
| [07 Inspector - ArtificialHorizon.png](<4.1.8 Antarmuka Pengguna/07 Inspector - ArtificialHorizon.png>) | Komponen ArtificialHorizon pada _Inspector_ |  |
| [08 Inspector - ClosablePanel.png](<4.1.8 Antarmuka Pengguna/08 Inspector - ClosablePanel.png>) | Komponen ClosablePanel pada _Inspector_ |  |
| [09 Inspector - FitPanelHeight.png](<4.1.8 Antarmuka Pengguna/09 Inspector - FitPanelHeight.png>) | Komponen FitPanelHeight pada _Inspector_ |  |
| [10 Inspector - ThemedButton.png](<4.1.8 Antarmuka Pengguna/10 Inspector - ThemedButton.png>) | Komponen ThemedButton pada _Inspector_ |  |
| [11 Inspector - TwoToneText.png](<4.1.8 Antarmuka Pengguna/11 Inspector - TwoToneText.png>) | Komponen TwoToneText pada _Inspector_ |  |
| [12 Hierarchy - HomeCanvas.png](<4.1.8 Antarmuka Pengguna/12 Hierarchy - HomeCanvas.png>) | Susunan objek HomeCanvas pada _Hierarchy_ |  |
| [13 Hierarchy - MenuCanvas dan FpvPanel.png](<4.1.8 Antarmuka Pengguna/13 Hierarchy - MenuCanvas dan FpvPanel.png>) | Susunan objek MenuCanvas dan FpvPanel pada _Hierarchy_ |  |
| [14 Editor - MenuCanvas.png](<4.1.8 Antarmuka Pengguna/14 Editor - MenuCanvas.png>) | Tampilan MenuCanvas pada Unity Editor | Panel masih kosong; isinya dibuat saat aplikasi berjalan (lihat nomor 22) |
| [15 Inspector - HandPanelButtons (Play mode).png](<4.1.8 Antarmuka Pengguna/15 Inspector - HandPanelButtons (Play mode).png>) | Komponen HandPanelButtons (_Play mode_) pada _Inspector_ |  |
| [16 Inspector - ControllerCaptions (Play mode).png](<4.1.8 Antarmuka Pengguna/16 Inspector - ControllerCaptions (Play mode).png>) | Komponen ControllerCaptions (_Play mode_) pada _Inspector_ |  |
| ★ [17 Editor - HomeCanvas.png](<4.1.8 Antarmuka Pengguna/17 Editor - HomeCanvas.png>) | Tampilan HomeCanvas pada Unity Editor |  |
| [18 Editor - FpvPanel.png](<4.1.8 Antarmuka Pengguna/18 Editor - FpvPanel.png>) | Tampilan FpvPanel pada Unity Editor |  |
| ★ [19 Gim - Halaman Home.png](<4.1.8 Antarmuka Pengguna/19 Gim - Halaman Home.png>) | Halaman Home pada aplikasi |  |
| [21 Gim - Level Mode.png](<4.1.8 Antarmuka Pengguna/21 Gim - Level Mode.png>) | Level Mode pada aplikasi |  |
| ★ [22 Gim - Menu.png](<4.1.8 Antarmuka Pengguna/22 Gim - Menu.png>) | Menu pada aplikasi | Diambil tanpa SITL |
| [23 Gim - Panel FPV.png](<4.1.8 Antarmuka Pengguna/23 Gim - Panel FPV.png>) | Panel FPV pada aplikasi | Diambil tanpa SITL (NO LINK) |
| [24 Gim - Panel Radio.png](<4.1.8 Antarmuka Pengguna/24 Gim - Panel Radio.png>) | Panel Radio pada aplikasi |  |

## 4.1.9 Starting Guide

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Inspector - StartingGuide.png](<4.1.9 Starting Guide/01 Inspector - StartingGuide.png>) | Komponen StartingGuide pada _Inspector_ |  |
| ★ [02 Gim - Slide 01.png](<4.1.9 Starting Guide/02 Gim - Slide 01.png>) | Slide 01 pada aplikasi |  |
| [03 Gim - Slide 02.png](<4.1.9 Starting Guide/03 Gim - Slide 02.png>) | Slide 02 pada aplikasi |  |
| ★ [04 Gim - Slide 03.png](<4.1.9 Starting Guide/04 Gim - Slide 03.png>) | Slide 03 pada aplikasi |  |
| [05 Gim - Slide 04.png](<4.1.9 Starting Guide/05 Gim - Slide 04.png>) | Slide 04 pada aplikasi |  |
| [06 Gim - Slide 05.png](<4.1.9 Starting Guide/06 Gim - Slide 05.png>) | Slide 05 pada aplikasi |  |
| [07 Gim - Slide 06.png](<4.1.9 Starting Guide/07 Gim - Slide 06.png>) | Slide 06 pada aplikasi |  |
| [08 Gim - Slide 07.png](<4.1.9 Starting Guide/08 Gim - Slide 07.png>) | Slide 07 pada aplikasi |  |
| [09 Gim - Slide 08.png](<4.1.9 Starting Guide/09 Gim - Slide 08.png>) | Slide 08 pada aplikasi |  |
| [10 Gim - Slide 09.png](<4.1.9 Starting Guide/10 Gim - Slide 09.png>) | Slide 09 pada aplikasi |  |
| [11 Gim - Slide 10.png](<4.1.9 Starting Guide/11 Gim - Slide 10.png>) | Slide 10 pada aplikasi |  |
| [12 Gim - Slide 11.png](<4.1.9 Starting Guide/12 Gim - Slide 11.png>) | Slide 11 pada aplikasi |  |
| [13 Gim - Slide 12.png](<4.1.9 Starting Guide/13 Gim - Slide 12.png>) | Slide 12 pada aplikasi |  |
| [14 Gim - Slide 13.png](<4.1.9 Starting Guide/14 Gim - Slide 13.png>) | Slide 13 pada aplikasi |  |

## 4.1.10 Model RC Transmitter

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| [01 Inspector - Prefab RadioMasterPocket.png](<4.1.10 Model RC Transmitter/01 Inspector - Prefab RadioMasterPocket.png>) | _Prefab_ RadioMasterPocket pada _Inspector_ |  |
| ★ [02 Editor - Prefab RadioMasterPocket.png](<4.1.10 Model RC Transmitter/02 Editor - Prefab RadioMasterPocket.png>) | Tampilan Prefab RadioMasterPocket pada Unity Editor |  |
| ★ [03 Inspector - HandheldRadio dan RadioCues (Play mode).png](<4.1.10 Model RC Transmitter/03 Inspector - HandheldRadio dan RadioCues (Play mode).png>) | Komponen HandheldRadio dan RadioCues (_Play mode_) pada _Inspector_ |  |

## 4.1.11 Level dan Misi

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Project - Aset Skenario.png](<4.1.11 Level dan Misi/01 Project - Aset Skenario.png>) | Aset Skenario pada jendela _Project_ |  |
| [02 Inspector - S1.png](<4.1.11 Level dan Misi/02 Inspector - S1.png>) | Aset skenario S1 pada _Inspector_ |  |
| [03 Inspector - S2.png](<4.1.11 Level dan Misi/03 Inspector - S2.png>) | Aset skenario S2 pada _Inspector_ |  |
| [04 Inspector - S3.png](<4.1.11 Level dan Misi/04 Inspector - S3.png>) | Aset skenario S3 pada _Inspector_ |  |
| [05 Inspector - S4.png](<4.1.11 Level dan Misi/05 Inspector - S4.png>) | Aset skenario S4 pada _Inspector_ |  |
| [06 Inspector - S5.png](<4.1.11 Level dan Misi/06 Inspector - S5.png>) | Aset skenario S5 pada _Inspector_ |  |
| [07 Inspector - S6.png](<4.1.11 Level dan Misi/07 Inspector - S6.png>) | Aset skenario S6 pada _Inspector_ |  |
| [08 Inspector - ScenarioVisuals.png](<4.1.11 Level dan Misi/08 Inspector - ScenarioVisuals.png>) | Komponen ScenarioVisuals pada _Inspector_ |  |
| ★ [09 Inspector - S1 (langkah, batas, dan rubrik dibuka).png](<4.1.11 Level dan Misi/09 Inspector - S1 (langkah, batas, dan rubrik dibuka).png>) | Aset skenario S1 (langkah, batas, dan rubrik dibuka) pada _Inspector_ |  |
| ★ [10 Inspector - S5 (daftar langkah dan rubrik).png](<4.1.11 Level dan Misi/10 Inspector - S5 (daftar langkah dan rubrik).png>) | Aset skenario S5 (daftar langkah dan rubrik) pada _Inspector_ |  |
| [11 Inspector - S6 (daftar langkah dan rubrik).png](<4.1.11 Level dan Misi/11 Inspector - S6 (daftar langkah dan rubrik).png>) | Aset skenario S6 (daftar langkah dan rubrik) pada _Inspector_ |  |
| [12 Gim - Kartu Pengarahan Level 1.png](<4.1.11 Level dan Misi/12 Gim - Kartu Pengarahan Level 1.png>) | Kartu Pengarahan Level 1 pada aplikasi |  |
| [13 Gim - Kartu Pengarahan Level 2.png](<4.1.11 Level dan Misi/13 Gim - Kartu Pengarahan Level 2.png>) | Kartu Pengarahan Level 2 pada aplikasi |  |
| [14 Gim - Kartu Pengarahan Level 3.png](<4.1.11 Level dan Misi/14 Gim - Kartu Pengarahan Level 3.png>) | Kartu Pengarahan Level 3 pada aplikasi |  |
| [15 Gim - Kartu Pengarahan Level 4.png](<4.1.11 Level dan Misi/15 Gim - Kartu Pengarahan Level 4.png>) | Kartu Pengarahan Level 4 pada aplikasi |  |
| [16 Gim - Kartu Pengarahan Level 5.png](<4.1.11 Level dan Misi/16 Gim - Kartu Pengarahan Level 5.png>) | Kartu Pengarahan Level 5 pada aplikasi |  |
| [17 Gim - Tampilan Level 3.png](<4.1.11 Level dan Misi/17 Gim - Tampilan Level 3.png>) | Tampilan Level 3 pada aplikasi |  |
| [18 Gim - Tampilan Level 4.png](<4.1.11 Level dan Misi/18 Gim - Tampilan Level 4.png>) | Tampilan Level 4 pada aplikasi |  |
| [19 Gim - Tampilan Level 5.png](<4.1.11 Level dan Misi/19 Gim - Tampilan Level 5.png>) | Tampilan Level 5 pada aplikasi |  |
| [20 Peta Rute Level 5.png](<4.1.11 Level dan Misi/20 Peta Rute Level 5.png>) | Peta Rute Level 5 |  |

## 4.1.12 Evaluasi Misi

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Inspector - ScenarioRunner.png](<4.1.12 Evaluasi Misi/01 Inspector - ScenarioRunner.png>) | Komponen ScenarioRunner pada _Inspector_ |  |
| ★ [02 Inspector - FlightView.png](<4.1.12 Evaluasi Misi/02 Inspector - FlightView.png>) | Komponen FlightView pada _Inspector_ |  |
| ★ [03 Inspector - SitlReset.png](<4.1.12 Evaluasi Misi/03 Inspector - SitlReset.png>) | Komponen SitlReset pada _Inspector_ |  |
| [04 Gim - Kartu Bantuan Level 1.png](<4.1.12 Evaluasi Misi/04 Gim - Kartu Bantuan Level 1.png>) | Kartu Bantuan Level 1 pada aplikasi |  |
| [05 Gim - Menu saat Langkah Berjalan.png](<4.1.12 Evaluasi Misi/05 Gim - Menu saat Langkah Berjalan.png>) | Menu saat Langkah Berjalan pada aplikasi |  |

## 4.1.13 Penilaian dan Debrief

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Inspector - FlightScorer.png](<4.1.13 Penilaian dan Debrief/01 Inspector - FlightScorer.png>) | Komponen FlightScorer pada _Inspector_ |  |
| [02 Inspector - DebriefPanel.png](<4.1.13 Penilaian dan Debrief/02 Inspector - DebriefPanel.png>) | Komponen DebriefPanel pada _Inspector_ |  |
| [03 Gim - Debrief Lulus Level 1 (skor contoh).png](<4.1.13 Penilaian dan Debrief/03 Gim - Debrief Lulus Level 1 (skor contoh).png>) | Debrief Lulus Level 1 (skor contoh) pada aplikasi | **Skor contoh** buatan `PanelCapture`, bukan hasil terbang |
| [04 Gim - Debrief Gagal Level 1 (skor contoh).png](<4.1.13 Penilaian dan Debrief/04 Gim - Debrief Gagal Level 1 (skor contoh).png>) | Debrief Gagal Level 1 (skor contoh) pada aplikasi | **Skor contoh** buatan `PanelCapture`, bukan hasil terbang |

## 4.1.14 Tabrakan dan Pemulihan

| Gambar | Usulan keterangan | Catatan |
|---|---|---|
| ★ [01 Inspector - CrashEffects.png](<4.1.14 Tabrakan dan Pemulihan/01 Inspector - CrashEffects.png>) | Komponen CrashEffects pada _Inspector_ |  |
| ★ [02 Inspector - CrashRecovery (Play mode).png](<4.1.14 Tabrakan dan Pemulihan/02 Inspector - CrashRecovery (Play mode).png>) | Komponen CrashRecovery (_Play mode_) pada _Inspector_ |  |
| [03 Efek Tabrakan - Serpihan Wahana (jatuh).png](<4.1.14 Tabrakan dan Pemulihan/03 Efek Tabrakan - Serpihan Wahana (jatuh).png>) | Efek Tabrakan - Serpihan Wahana (jatuh) | Uji di Editor, lihat catatan di bawah |
| [04 Hierarchy - Serpihan Wahana (Play mode).png](<4.1.14 Tabrakan dan Pemulihan/04 Hierarchy - Serpihan Wahana (Play mode).png>) | Susunan objek Serpihan Wahana (_Play mode_) pada _Hierarchy_ | Uji di Editor, lihat catatan di bawah |
| ★ [05 Efek Tabrakan - Serpihan Wahana (di tanah).png](<4.1.14 Tabrakan dan Pemulihan/05 Efek Tabrakan - Serpihan Wahana (di tanah).png>) | Efek Tabrakan - Serpihan Wahana (di tanah) | Uji di Editor, lihat catatan di bawah |
| [06 Inspector - CrashEffects (daftar bagian wahana).png](<4.1.14 Tabrakan dan Pemulihan/06 Inspector - CrashEffects (daftar bagian wahana).png>) | Komponen CrashEffects (daftar bagian wahana) pada _Inspector_ |  |

## Catatan

1. **Gambar serpihan (4.1.14 nomor 03, 04, dan 05).** Gambar diambil dengan fungsi _Test crash here_ di _Play mode_. Wahana diangkat 4 m dan opsi _Split Left Right_ pada sayap dimatikan sementara di memori. Dengan pengaturan asli, fungsi ini berhenti dengan `MissingReferenceException` di `CrashEffects.CutToSide`.
2. **Pemulihan ke pad tidak terpotret.** Pada uji tersebut SITL tetap diam di pad, sehingga _reset_ tidak dijalankan.
3. **Gambar "Gim" disalin dari `PanelShots`.** Gambar tersebut dibuat dengan `PanelCapture` tanpa SITL. Tampilan Level 3 sampai 5 berasal dari `ThesisFigureCapture`.
4. **Belum ada:** masukan langsung dari Radiomaster dan tampilan dari dalam _headset_.
