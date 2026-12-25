# 图标投放目录

本目录中的 `<slot-id>.png` 会被 `IconSlot` 自动发现并显示（按 `.png`、`.svg`、`.jpg`、`.jpeg`、`.webp` 的顺序查找，`Source` 属性可显式覆盖）。

当前已接入的 11 个槽位：

- `brand.avatar.png`（来自角色立绘的圆形头像）
- `nav.launch.png`
- `nav.frame.png`
- `nav.view.png`
- `nav.gameplay.png`
- `nav.dev.png`
- `status.mini.png`
- `page.launch.png`
- `card.start.png`
- `card.quick.png`
- `note.heart.png`

替换图标时直接覆盖同名文件并重新构建即可，布局无需改动。尺寸、来源和裁切规则见仓库根目录的 `docs/icon-slots.md`；裁切脚本位于 `tools/process_icons.py`。
