# 图标槽位与素材处理说明

素材来自用户提供的两张图：

- `source-assets/icon-sheet.jpg`（864×1152，12 枚带文字标签的图标资源集）
- `source-assets/character-art.jpg`（1024×1024，角色全身立绘）

裁切、去背、归一化与头像/ICO 生成统一由 `tools/process_icons.py` 完成，可重复执行：

```powershell
python .\tools\process_icons.py
```

## 已接入的 11 个槽位

| 槽位 ID | 来源 | 界面占位（DIP） | 说明 |
|---|---|---:|---|
| `brand.avatar` | 角色立绘圆形裁切 | 112×112 | 圆形裁切 + 浅色描边，448px 透明 PNG |
| `nav.launch` | 资源集「启动」 | 30×30 | 三角播放图标 |
| `nav.frame` | 资源集「帧率与画面」 | 30×30 | 粉色宝石 |
| `nav.view` | 资源集「视角与镜头」 | 30×30 | 相机 + 爱心 |
| `nav.gameplay` | 资源集「玩法与快捷」 | 30×30 | 手柄 + 礼物盒 |
| `nav.dev` | 资源集「高级 · DEV」 | 30×30 | 齿轮 |
| `status.mini` | 资源集「游戏状态」中心爱心 | 24×24 | 去掉两侧心电线，保留爱心与手柄，缩小后仍可辨认 |
| `page.launch` | 资源集「启动」 | 44×43 | 页头大图标 |
| `card.start` | 资源集「开始游戏」 | 28×28 | 皇冠手柄 |
| `card.quick` | 资源集「快速开关」 | 28×28 | 暖黄星星 |
| `note.heart` | 资源集「游戏状态」中心爱心 | 16×16 | 页脚提示小爱心 |

`status.mini` 与 `note.heart` 共用 `docs/icons/heart.png`，避免把带长心电线的完整图标缩到 16–24px 后主体过小。

## 图标资源集 12 枚的去向

裁切后的母版保存在 `docs/icons/library/`（256×256 透明 PNG）：

| 资源集名称 | 母版文件 | 去向 |
|---|---|---|
| 应用图标 | `app.png` | 备用；原图右下角带 “R” 标记，未用作程序图标 |
| 启动 | `launch.png` | `nav.launch`、`page.launch` |
| 帧率与画面 | `frame.png` | `nav.frame` |
| 视角与镜头 | `view.png` | `nav.view` |
| 玩法与快捷 | `gameplay.png` | `nav.gameplay` |
| 高级 · DEV | `dev.png` | `nav.dev` |
| 开始游戏 | `start.png` | `card.start` |
| 快速开关 | `quick.png` | `card.quick` |
| 游戏状态 | `status.png` | 备用完整心电爱心；槽位使用中心爱心裁切 |
| 路径与浏览 | `browse.png` | 备用（后续页面/浏览控件） |
| 显示模式 | `display.png` | 备用（后续显示设置页） |
| 设置与配置 | `settings.png` | 备用（后续高级设置页） |

另外生成：

- `src/LinneaLauncher/Assets/Launcher.ico`：由角色立绘裁切的圆角方形程序图标（256/128/64/48/32/24/16 多尺寸），用于 exe 与窗口/任务栏图标。
- `docs/icons/avatar.png` 与 `docs/icons/heart.png`：头像与爱心母版。

## 去背与裁切规则

1. 以每个图标在资源集中的实际墨迹范围加约 10px 安全边距为裁切框，排除下方中英文标签。
2. 取裁切框边缘亮色像素的中位数作为纸面底色，从边缘做连通域漫水填充（RGB 欧氏距离 < 15 视为背景）；被轮廓包住的眼白、高光、白屏等内部浅色不会被误删。
3. 边缘 2px 环带按到底色的距离计算软 alpha，并用逆混合公式去掉半透明边缘里的白底污染，避免在粉色侧栏上出现白边。
4. 去掉面积小于 6px 的孤立噪点，保留星芒与小心心。
5. 按内容包围盒裁切并等比缩放，居中放入 256×256 透明画布，内容最多占画布 92%。

## 替换与扩展

- 直接替换 `src/LinneaLauncher/Assets/Icons/<slot-id>.png` 即可，`IconSlot` 会自动加载，不需要改 XAML。
- 也支持 `.svg`、`.jpg`、`.jpeg`、`.webp`；同名多后缀时优先级为 png → svg → jpg/jpeg → webp。
- 页头/卡片内图标允许超出文字基线向左探出（`card.start`、`card.quick` 的 StackPanel 左移 4px），替换素材时保持透明边距即可延续该对齐。
- 当某个槽位没有对应素材时自动透明留空；按 `F12` 可显示空白槽位的虚线描边和槽位 ID（当前 11 个槽位均已补齐，不再出现描边）。
