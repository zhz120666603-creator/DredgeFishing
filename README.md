# 深空暗涌 / DredgeFishing

《深空当铺》（Probably Stolen）的钓鱼、畸变鱼、养殖、潮汐收藏与造物系统模组。作者：Loui。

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
