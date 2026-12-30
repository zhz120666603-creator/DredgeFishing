# -*- coding: utf-8 -*-
"""电脑版部署：保留 DLL 内嵌资源，并随包提供官方八语言 Localization CSV。

清理旧散装 Textures / 介绍.txt；保留 Localization 中第三方额外语言（如 ko.csv）
及玩家自己的 fishing_config.json，仅更新本 Mod 的八份官方语言表。
"""
import argparse, os, shutil

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--package-only", action="store_true", help="只更新项目内电脑版成品，不写游戏目录")
args = parser.parse_args()

BASE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(BASE)  # ...\深空暗涌
SRC = os.path.join(BASE, "DredgeFishing")
DLL = os.path.join(SRC, "bin", "Release", "DredgeFishing.dll")
TARGETS = [
    r"E:\steam\steamapps\common\Probably Stolen\Mods\DredgeFishing",
    os.path.join(ROOT, "成品", "深空暗涌-Mod"),
]
if args.package_only:
    TARGETS = [os.path.join(ROOT, "成品", "深空暗涌-Mod")]
# DLL、清单、预览图及八份可独立翻译的 Localization CSV。
ROOT_FILES = ["manifest.xml", "preview.png"]
# 旧版散装资源 / 旧说明，部署时从目标目录移除（内容已内嵌进 DLL）。
OBSOLETE_DIRS = ["Textures"]
LOCALIZATION_LANGS = ("zh", "en", "de", "es", "fr", "ja", "pl", "ru")
OBSOLETE_FILES = ["介绍.txt", "使用说明.txt"]

for tgt in TARGETS:
    os.makedirs(tgt, exist_ok=True)
    for d in OBSOLETE_DIRS:
        p = os.path.join(tgt, d)
        if os.path.isdir(p):
            shutil.rmtree(p)
            print("  removed legacy dir:", p)
    for f in OBSOLETE_FILES:
        p = os.path.join(tgt, f)
        if os.path.exists(p):
            os.remove(p)
            print("  removed legacy file:", p)

    shutil.copy2(DLL, os.path.join(tgt, "DredgeFishing.dll"))
    for f in ROOT_FILES:
        shutil.copy2(os.path.join(SRC, f), os.path.join(tgt, f))

    # 保持官方本地化表可直接读取；不要删除第三方韩语等额外语言。
    loc_tgt = os.path.join(tgt, "Localization")
    os.makedirs(loc_tgt, exist_ok=True)
    for lang in LOCALIZATION_LANGS:
        name = lang + ".csv"
        shutil.copy2(os.path.join(SRC, "EmbeddedAssets", "Localization", name), os.path.join(loc_tgt, name))

    files = sorted(os.listdir(tgt))
    print("deployed ->", tgt, "| files:", files)