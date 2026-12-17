# PCVR 正式三场景未引用资产只读审计报告

> 生成时间：2026-12-17 09:10:51  
> 审计白名单根场景：Assets/Scenes/RaceTest_NewTrack_2500.unity、Assets/Scenes/Bridge_Standalone.unity、Assets/Scenes/Ocean_Tunnel_Track.unity + `Resources/` + `Settings/` + `XR/`  
> 活跃依赖资产总数：**2331** · 未被引用资产数：**4325** · 未引用总占用：**1841.8 MB**

## 一、按一级目录汇总（可外移隔离观察）

| 目录 | 未引用文件数 | 可释放磁盘空间 (MB) |
|---|---:|---:|
| `Assets/LeartesStudios` | 594 | 686.5 |
| `Assets/_Game` | 3018 | 430.0 |
| `Assets/Davis3D` | 125 | 282.9 |
| `Assets/BeautifulSky` | 143 | 163.9 |
| `Assets/_Import` | 30 | 128.2 |
| `Assets/UniversalVehicleController` | 255 | 99.0 |
| `Assets/Scenes` | 2 | 23.8 |
| `Assets/VRTemplateAssets` | 79 | 22.4 |
| `Assets/Samples` | 75 | 4.4 |
| `Assets/TextMesh Pro` | 4 | 0.7 |

## 二、体积 Top 50 未引用单文件

| 大小 (MB) | 路径 |
|---:|---|
| 75.66 | `Assets/_Game/Vehicles/Ferrari812/Ferrari812.FBX` |
| 75.66 | `Assets/_Import/Ferrari812/Ferrari812.fbx` |
| 64.00 | `Assets/Davis3D/OceanEnvironmentPack/Textures/LandscapeTextures/T_Landscape_Shells_Dif.TGA` |
| 34.27 | `Assets/Davis3D/OceanEnvironmentPack/Textures/LandscapeTextures/T_Sand_B_Dif.png` |
| 31.36 | `Assets/Davis3D/OceanEnvironmentPack/Textures/LandscapeTextures/T_Sand_B_Norm.png` |
| 26.87 | `Assets/Davis3D/OceanEnvironmentPack/Textures/LandscapeTextures/T_SandBasic_Dif.png` |
| 23.74 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_11.asset` |
| 22.42 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_20.asset` |
| 22.02 | `Assets/Davis3D/OceanEnvironmentPack/Textures/LandscapeTextures/T_Landscape_Shells_Norm.png` |
| 21.15 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Rock_N.png` |
| 20.05 | `Assets/UniversalVehicleController/Scenes/Terrains/Terrain_Drift.asset` |
| 19.65 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_09.asset` |
| 19.23 | `Assets/Scenes/RaceTest.unity` |
| 17.57 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_10.asset` |
| 17.23 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_21.asset` |
| 16.92 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_22.asset` |
| 16.73 | `Assets/LeartesStudios/UnderwaterShip/Art/Meshes/Meshes/Props/CabinFurniture/SM_TableCloth.fbx` |
| 15.48 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_12.asset` |
| 15.24 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_15.asset` |
| 14.66 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_03.asset` |
| 13.77 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_02.asset` |
| 13.46 | `Assets/Davis3D/OceanEnvironmentPack/Textures/LandscapeTextures/T_Sand_B_Roughness.png` |
| 12.53 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_16.asset` |
| 11.57 | `Assets/_Import/Ferrari812/Textures/leather_bump.png` |
| 11.12 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Moss_B.PNG` |
| 10.67 | `Assets/Davis3D/OceanEnvironmentPack/Sounds/S_UnderwaterAmbience_B.WAV` |
| 10.67 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_moss_N.png` |
| 10.19 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Carpet_N.png` |
| 10.17 | `Assets/_Import/Ferrari812/Textures/harry_e_velvet_ney_01.jpg` |
| 9.91 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Mattress_N.png` |
| 9.81 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_17.asset` |
| 9.80 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_07.asset` |
| 9.72 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Carpet_B.PNG` |
| 9.19 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Moss_ORM.PNG` |
| 8.83 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Sand_B.PNG` |
| 8.52 | `Assets/LeartesStudios/UnderwaterShip/Scene/URP_UnderwaterShip.unity` |
| 8.51 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Barnacles_B.PNG` |
| 8.48 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Bedding_N.png` |
| 8.47 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_08.asset` |
| 8.13 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Ground_B.PNG` |
| 7.93 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Mattress_B.PNG` |
| 7.93 | `Assets/_Game/Environment/NewTrack/CityStreet/Meshes/CityGroup_13.asset` |
| 7.88 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Barnacles_ORM.PNG` |
| 7.69 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Sand_N.png` |
| 7.22 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Cargo_N.png` |
| 7.18 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Sand_ORM.PNG` |
| 7.11 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Books_ORM.PNG` |
| 7.09 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Table_B.PNG` |
| 6.94 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Barrel_N.png` |
| 6.91 | `Assets/LeartesStudios/UnderwaterShip/Art/Textures/T_Books_B.PNG` |

> **安全清理建议**：切勿直接删除；可将上述确认不需要的目录/文件连同 `.meta` 按原相对路径移动到工程外 `D:\Unity_Backups\vr_racing_unused_assets\`，打包并跑通全流程确认无缺图后再清理。
