# 深空暗涌 / DredgeFishing

《深空当铺》（Probably Stolen）的钓鱼、畸变鱼、养殖、潮汐收藏与造物系统模组。作者：Loui。

## 当前版本 / Current Version

- GitHub 开发源码：**v3.47.56**（电脑 / 手机）；Steam 创意工坊正式版本：**v3.47.56**。
- v3.47.56：优化宝箱掉落、开箱音效及动态背景；奖励手动逐件查看；五档箱体统一100信用点、基础掉率5%、100竿白银及以上保底，并强化鱼竿与科技鱼箱升级加成。修复生成器银箱重复和开箱占格异常，双端离线回归及原版扫描通过，实机体验仍待验证。
- v3.47.52 修复快速交通地图上收藏室鱼形入口误显示；电脑和手机均在地图打开时隐藏，关闭回到店铺恢复。双端离线回归及游戏扫描通过，实际游戏内效果待验证。
- v3.47.51 修复拾荒界面兼容问题：仅对原版拾荒、返回按钮补充必要监听，避免误绑定其他 MOD（如回收处）的按钮、重复消耗次数，并保留其他 MOD 的监听和禁用状态。双端构建、游戏扫描、离线回归通过；实际游戏内兼容性仍待验证。
- v3.47.49 包含五档海底宝箱、成就徽章、渔获品质特效与数值修复。
- This repository updates the main mod only; the optional story add-on is not included in this update. Historical handoff documents may be older than the current source; use the manifest and this section for current status.

## 开发目录

- `modbuild/DredgeFishing/`：电脑版主源码及内嵌贴图、音效、本地化资源。
- `modbuild/DredgeFishing-Mobile/`：同步生成的手机版工程。
- `modbuild/tests/`：离线回归检查。
- `设计/`、`素材/`、`深空暗涌v348新图/`：开发设计、原始素材与工作图。
- `00-最新接手必读.md`、`DEV_NOTES.md`：交接与开发记录。注意历史交接文件中的版本信息可能已过时，优先以当前 manifest 与最新 DEV_NOTES 为准。

## 构建

需要 .NET SDK、Python，以及自己合法安装的 Probably Stolen 游戏和对应 Managed 依赖。工程当前默认使用本机 Steam 游戏位置；如在其他电脑构建，使用本机实际路径。不要把游戏程序集、SteamCMD、Steam 登录信息或存档提交到仓库。

在 `modbuild` 目录中运行 `python sync_mobile_from_pc.py --build` 生成并编译手机版及电脑版；参考 `AGENTS.md` 与 `DEV_NOTES.md` 运行相应验证。发布、安装和实机测试是独立步骤。

仓库是开发版源码备份，不代表任何未发布改动已上传 Steam 工坊。正式发布需用户另行确认。游戏原文件、反编译资料、发布凭据、构建缓存、历史备份、安装包均留在本地。未经作者许可不公开分发仓库内容。
