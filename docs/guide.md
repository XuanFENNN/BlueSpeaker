<h1>用电脑播放手机里的声音</h1>

<p>打开 BlueSpeaker，用手机蓝牙连接电脑，再在手机上播放音乐、播客或视频。手机和平板无需安装软件，也无需连接同一个 Wi-Fi。</p>

<p><a href="#prepare">下载与解压</a> · <a href="#pc">电脑准备</a> · <a href="#android">安卓</a> · <a href="#apple">iPhone / iPad</a> · <a href="#pair">配对码</a> · <a href="#sound">检查声音</a> · <a href="#tray">后台与退出</a> · <a href="#help">常见问题</a></p>

<blockquote>
<p><strong>已经配对过？</strong> 确认电脑上的 BlueSpeaker 仍在运行。在手机蓝牙设置的「已配对设备」或「我的设备」中点电脑名称，看到「音频已连接」后直接播放。不需要每次重新配对。</p>
</blockquote>

<a name="prepare"></a>
<h2>1　下载并解压到电脑</h2>

<p>需要一台支持经典蓝牙的 Windows 电脑（64 位 Windows 10 版本 2004 及以上或 Windows 11），以及一部能向蓝牙音箱发送媒体音频的手机或平板。</p>

<ol>
<li>在电脑上点击 <a href="https://github.com/XuanFENNN/BlueSpeaker/releases/latest/download/BlueSpeaker.zip"><strong>下载 BlueSpeaker.zip</strong></a>。如果进入了 <a href="https://github.com/XuanFENNN/BlueSpeaker/releases/latest">版本页面</a>，展开下方的 <strong>Assets</strong>，选择 <code>BlueSpeaker.zip</code>。带有 <code>Source code</code> 的文件是源代码。</li>
<li>在「下载」文件夹中找到压缩包，右键选择<strong>全部解压缩</strong>或<strong>全部提取</strong>，选一个以后不会移动的文件夹。</li>
<li>进入解压后的文件夹，双击紫蓝色波形图标的 <strong>BlueSpeaker.exe</strong>。如果系统隐藏了扩展名，你看到的可能只有 <strong>BlueSpeaker</strong>，文件类型应为「应用程序」。</li>
</ol>

<p align="center"><img src="download.svg" width="760" alt="下载文件示意图。选择 BlueSpeaker.zip，解压后双击带波形图标的 BlueSpeaker.exe。"></p>

<p>如果你从下载包里打开了这份指南，直接运行同目录的程序即可。升级旧版时，先从托盘菜单选择「退出」，再替换文件。</p>

<a name="pc"></a>
<h2>2　在电脑上找到要连接的名称</h2>

<ol>
<li>点击程序里的「蓝牙设置」，确认 Windows 蓝牙已开启，然后回到 BlueSpeaker。</li>
<li>确认左下方的<strong>允许手机搜索并自动接收</strong>已勾选。右上角出现绿点和<strong>可被搜索</strong>，表示电脑已准备好。</li>
<li>记下蓝牙图标下方的大字。示例里是 <strong>Studio-PC</strong>，你的电脑会显示自己的名称。下一步请在手机上找这个名称，图标可能是一台电脑。</li>
</ol>

<p align="center"><img src="quickstart.png" width="440" alt="BlueSpeaker 等待连接的窗口。右上角显示可被搜索，中间显示电脑名称 Studio-PC，左下角的自动接收已勾选。"></p>

<p>首次打开时，「音频来源」下方显示操作提示很正常。配对成功后，这里才会列出手机。以下两种手机操作只需选一种。</p>

<a name="android"></a>
<h2>3A　安卓手机或平板</h2>

<ol>
<li>从屏幕顶部下滑，长按蓝牙图标进入蓝牙设置。也可以打开「设置」搜索「蓝牙」。</li>
<li>开启蓝牙，点「与新设备配对」或「扫描」，在「可用设备」中点<strong>电脑名称</strong>。各品牌的菜单文字可能不同。</li>
<li>出现配对请求时，按<a href="#pair">第 4 步</a>核对。配对后若声音仍从手机播放，点电脑名称旁的齿轮或箭头，查看是否有<strong>媒体音频</strong>或「音频」开关，有就打开。</li>
</ol>

<p align="center"><img src="android.svg" width="760" alt="安卓操作示意图。左侧在可用设备列表点 Studio-PC，右侧在电脑的蓝牙详情里打开媒体音频。"></p>

<p>如果手机还连着耳机或车机，先在媒体播放器的输出设备菜单中选择电脑，或暂时断开其他音频设备。参考 <a href="https://support.google.com/android/answer/9417604?hl=zh-Hans">Android 蓝牙配对说明</a>和<a href="https://support.google.com/android/answer/9769184?hl=zh-Hans">媒体音频排查方法</a>。</p>

<a name="apple"></a>
<h2>3B　iPhone 或 iPad</h2>

<ol>
<li>打开<strong>设置 → 蓝牙</strong>，打开蓝牙并停留在这一页。在「其他设备」中点<strong>电脑名称</strong>。如果之前配对过，请在「我的设备」中找。</li>
<li>出现配对请求时，按<a href="#pair">第 4 步</a>核对。等设备名称旁显示「已连接」后，播放一段音频。</li>
<li>如果声音还从手机或平板传出，打开<strong>控制中心</strong>，在「正在播放」区域点播放位置图标，选中电脑。大多数机型从右上角向下轻扫打开控制中心，带主屏幕按钮的 iPhone 从屏幕底部向上轻扫。</li>
</ol>

<p align="center"><img src="apple.svg" width="760" alt="苹果设备操作示意图。左侧在其他设备中点 Studio-PC，右侧点正在播放区域的播放位置按钮，选择带对勾的电脑。"></p>

<p>上图右侧把播放位置按钮和展开后的列表放在一起示意。不同系统版本的图标可能不同。参考 Apple 的 <a href="https://support.apple.com/zh-cn/guide/iphone/iph01b6ea9a3/ios">iPhone 音频输出说明</a>和 <a href="https://support.apple.com/zh-cn/guide/ipad/ipad913af4df/ipados">iPad 音频输出说明</a>。</p>

<a name="pair"></a>
<h2>4　首次配对，核对两台设备上的数字</h2>

<ol>
<li>手机点了电脑名称后，查看电脑右下角有没有「添加设备」或蓝牙连接通知。若有，点击通知打开确认框。没有看到时可打开 Windows 通知中心查看。</li>
<li>确认请求来自自己的设备。如果两端显示数字，请逐位核对。<strong>只有两边一致时</strong>才在手机点「配对」，在电脑点「是」或「连接」。数字不同或请求来源不明时请取消。</li>
<li>完成系统确认后，BlueSpeaker 会自动接收。已配对的设备通常可以跳过这一步。</li>
</ol>

<p align="center"><img src="pair.svg" width="760" alt="配对码示意图。核对手机和电脑上显示的数字，两边一致才确认。具体数字以实际弹窗为准。"></p>

<blockquote>
<p><strong>电脑没有收到请求？</strong> 让手机停留在蓝牙设置页，在 BlueSpeaker 点击「蓝牙设置」。Windows 11 选择「添加设备 → 蓝牙」，Windows 10 选择「添加蓝牙或其他设备 → 蓝牙」。在电脑上点手机名称，按提示完成配对。参考 <a href="https://support.microsoft.com/zh-cn/windows/hardware/bluetooth/pair-a-bluetooth-device-in-windows">微软配对说明</a>。</p>
</blockquote>

<a name="sound"></a>
<h2>5　确认声音从电脑出来</h2>

<p>窗口中间和手机名称下方出现绿色的<strong>音频已连接</strong>，说明媒体通道已经打开。只有「已配对」时，电脑和手机相互认识，但音频通道可能尚未打开。</p>

<p align="center"><img src="connected.png" width="440" alt="接收成功的示例窗口。我的手机下方显示音频已连接，右侧有断开按钮，底部列出声音输出设备。"></p>

<ol>
<li>把两端音量调到较低的舒适水平，打开手机上的音乐或视频，按播放。连接后软件会转送当前媒体，暂停中的播放器需要手动恢复。</li>
<li>看软件下方的<strong>声音输出</strong>。想用电脑外放却显示耳机或显示器？点击这一栏，在 Windows「声音」设置的「输出」中选择电脑扬声器。</li>
<li>暂停再恢复手机上的播放，确认电脑的声音也随之停止、恢复。测试通过后就能把窗口收起来。</li>
</ol>

<a name="tray"></a>
<h2>6　收起窗口、重新打开和彻底退出</h2>

<ul>
<li><strong>边听边工作</strong>　默认勾选「关闭时最小化到托盘」。点右上角的 × 或按 Alt + F4，窗口会隐藏，音频继续播放。点减号也能收到托盘。</li>
<li><strong>重新打开</strong>　在电脑屏幕右下角、时钟旁找紫蓝色的波形图标。没看到就点小箭头 <strong>∧</strong> 展开隐藏的图标。左键点图标，或再次双击 BlueSpeaker.exe。</li>
<li><strong>只断开手机</strong>　点击手机旁的「断开」，或右键托盘图标选择「断开当前设备」。程序继续运行。</li>
<li><strong>完全退出</strong>　右键波形图标，点击菜单最下方的<strong>退出</strong>。音频连接和托盘图标会一起关闭。想让 × 直接退出，可在窗口或托盘菜单取消「关闭时最小化到托盘」。</li>
</ul>

<p align="center"><img src="tray.svg" width="760" alt="托盘操作示意图。点任务栏的小箭头展开图标，右键紫蓝色波形图标，选择底部的退出。"></p>

<h3>下次只想在手机上操作</h3>

<p>勾选「开机自启动」并保留「允许手机搜索并自动接收」。下一次登录 Windows 后，软件会直接进托盘。你可以在手机的已配对列表中选择电脑。只有在希望电脑启动程序时主动联系上次设备的情况下，才需要勾选「启动时连接上次设备」。退出本次运行不会取消开机自启动。</p>

<a name="help"></a>
<h2>遇到问题，从当前看到的状态排查</h2>

<h3>手机搜不到电脑</h3>
<p>先看软件右上角是否显示「可被搜索」，再分别检查两端蓝牙开关。已配对的电脑可能只出现在「我的设备」或「已配对设备」。让两台设备靠近，重新扫描，仍找不到时可从电脑发起<a href="#pair">配对</a>。</p>

<h3>手机显示已配对，但软件没列出手机</h3>
<p>等 Windows 完成设备设置，再点「音频来源」右边的圆形刷新按钮。它只刷新支持发送媒体音频的已配对设备。蓝牙耳机、鼠标或只接收声音的音箱通常不会出现在这里。</p>

<h3>只显示「已配对」或「等待手机连接」</h3>
<p>在手机蓝牙列表点一次电脑名称。若没有接通，试试软件中手机旁边的「连接」。换手机时，先从原来的手机断开。仍不成功时，可在两端移除对方的配对记录，再从<a href="#pc">第 2 步</a>重新配对。</p>

<h3>显示「音频已连接」，但听不到声音</h3>
<p>按声音传递的方向逐项检查。先看手机是否正在播放、媒体音量是否打开，再检查<a href="#android">安卓的媒体音频</a>或<a href="#apple">苹果设备的播放位置</a>。最后检查电脑是否静音，以及<a href="#sound">声音输出</a>是否选对。软件接收媒体音频，不提供通话或麦克风功能。蓝牙播放可能有延迟。</p>

<h3>登录后没看到窗口</h3>
<p>开启自启动时，软件会安静地进入托盘。先按<a href="#tray">第 6 步</a>找波形图标。若找不到，双击程序查看「开机自启动」是否已勾选，并检查 Windows「设置 → 应用 → 启动」。移动过程序文件夹时，请在新位置重新启用自启动。</p>

<p><a href="#prepare">回到第一步</a> · <a href="https://github.com/XuanFENNN/BlueSpeaker">项目主页</a> · <a href="https://github.com/XuanFENNN/BlueSpeaker/issues">反馈问题</a></p>
