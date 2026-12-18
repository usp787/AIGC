# 从一架小飞机开始

试验顺序建议为 1 → 2 → 3，再按兴趣选 4 或 5。下方引用框均为可复制的起步提示词。公开案例给出了方法和提示词，模型版本与多轮修改会影响最后的效果。

## 1　让 LLM 从零写一个游戏

先用 Chrome 或 Edge 打开 [追光航线](flight.html)，按「开始游戏」。要测从零生成的能力，可以在空目录中开启新对话，避免模型直接读取现成代码。

> 写一个原创的单文件 HTML Canvas 飞行游戏。画布 1280×720，红色螺旋桨飞机在左侧，玩家用上下键或鼠标改变高度。20 秒内依次飞来 16 颗星，收集 10 颗胜利。最高垂直速度 420 像素/秒，相邻星星之间至少相隔 1 秒，高度差不超过 270 像素。先做可玩的版本，保证每颗星只能计一次分，结束后能重新开始。禁止外部素材、联网请求和运行时模型调用。请用浏览器验证键盘、失败、胜利和重开。

第二轮只改画面，便于判断玩法有没有退化。

> 保留玩法、碰撞和计分。把画面改成复古旅行海报，日落、灯塔、海面反光和三层速度不同的岛屿。飞机爬升时机头抬起，下降时机头下压。检查飞机在最高和最低位置都不会被裁掉。

参考 [Codex Pet Arena 的分轮提示](https://developers.openai.com/showcase/codex-pet-arena)。若想观察程序改动的效果，也可以直接让模型复制 flight.html 到 flight-v2.html，再增加连击奖励。

## 2　同一份代码输出动画

页面里的「看动画」和「导出 10 秒短片」使用预设航线，导出时保持页面在前台。[已导出的样片](flight.webm) 没有音轨。可以这样尝试精确控制镜头。

> 复制 flight.html 为 shot.html，只修改自动飞行和录制模式。0 至 3 秒飞机保持平飞，3 至 7 秒平滑爬升 140 像素，7 至 10 秒改平。保持横向跟拍，机头方向随升降速度变化，去掉所有游戏界面。给我第 0、5、9 秒的画面检查构图。保留原有游戏操作。

要做数据讲解视频，可以让编程助手按 [Remotion 官方入门](https://www.remotion.dev/docs/agents/) 在新目录创建项目，准备 Node.js、npm 和首次下载依赖所需的网络。个人本地渲染可免费使用，见 [授权说明](https://www.remotion.dev/docs/license/pricing)。

> 用 Remotion 制作一段 10 秒、30 fps、1280×720 的飞行高度演示。高度数据是虚构示例，0、2、4、6、8、10 秒分别对应 100、100、160、230、240、240 米。左侧显示高度读数，右侧折线逐帧绘制，终点由一架矢量小飞机标记。全部动画由当前帧驱动，先检查第 0、150、299 帧，再本地导出无声 MP4。不要调用付费 API。

参考 [图表动画](https://www.remotion.dev/prompts/bar-line-chart-combined) 和 [火箭发射时间线](https://www.remotion.dev/prompts/rocket-launches-timeline)。

## 3　把同一张首帧交给视频模型

使用 [flight.png](flight.png)。先让语言模型把动作压缩到一个镜头，再把图和下面的运动提示交给图生视频模型。对照代码动画，观察飞机机翼是否变形、灯塔是否重复出现、前景是否比远景移动得快。

> A continuous side tracking shot. The red plane flies steadily to the right, staying in the left third of the frame. Its propeller spins rapidly. The lighthouse drifts left while the distant mountains move more slowly. Sunlight shimmers on the water. Preserve the flat vintage travel poster illustration.

**云端试验**　[Runway 网页](https://runway.com/pricing) 免费账户有一次性 125 积分，成片带水印，模型列表会变动。先看账户可用的图生视频模型和提交前显示的积分，能选时先生成 5 秒。不要把私人图片上传给第三方。详见 [免费计划](https://help.runwayml.com/hc/en-us/articles/50404627334547-Free-plan-details)。

**本地试验**　安装 [Comfy Desktop](https://docs.comfy.org/installation/desktop/install)，在模板库搜索 Wan2.2 5B，选择本地 TI2V 模板。按 [官方工作流](https://docs.comfy.org/tutorials/video/wan/wan2_2) 下载指定的 5B FP16 主模型、UMT5 FP8 和 Wan2.2 VAE 即可。选中 Load image 节点，若为旁路则按 Ctrl+B 启用，加载 flight.png。在 Wan22ImageToVideoLatent 中先试 640×352、33 帧，填入上面的提示词并固定种子。若内存不足，关闭其他大型应用并尝试 17 帧。参数是试验建议，未在此电脑实测。记录工作流 JSON、模型版本和种子，下一轮只改一个变量。

## 4　从 2D 换到 3D

参考 [Little Ritual](https://developers.openai.com/showcase/little-ritual) 的小星球和任务设计，先减少需要制作的素材。使用免费的 [Three.js](https://github.com/mrdoob/three.js)。

> 用 Three.js 和 Vite 做一款原创的低多边形小行星飞行游戏。用几何体拼红色飞机和灯塔，飞机自动沿球面飞行，左右键转向，镜头跟随球面法线，穿过三道光环就获胜。先只做一颗星球，不加载外部模型。把三道环放在一条可以飞通的弧线上。请启动本地预览，验证越过极点时相机不会翻转，然后再添加海面和云。

## 5　模拟开发者给游戏拍宣传片

> 基于 flight.html 新建一个版本。以固定 60 Hz 更新游戏，记录每个模拟步的控制输入，保存到 JSON。增加回放功能，用同一关卡配置和初始状态重放成功的一局。验证重放命中的星星编号和最终分数都与原局相同，再加入隐藏界面导出精彩片段的按钮。

这项扩展可用来比较两种视频来源。现有小样的自动飞行是预设动画，完成扩展后就能导出玩家真实操作的回放。
