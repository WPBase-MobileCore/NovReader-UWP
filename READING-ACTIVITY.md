# 阅读活动和书卡

本次没有修改包标识、版本、发布者或原有最低系统 14393。客户端按相邻目录 MobileCore-SDK 引用公开 C# 源码。非相邻目录可通过 MSBuild 的 MobileCoreSdkSource 属性指定 MegaApp.Sdk.Uwp 源文件夹。还原时需要 Newtonsoft.Json 13.0.3。

## 阅读活动

从「设置 → MobileCore 阅读活动」连接账号。浏览器 OAuth 使用 novreader 和 novreader://auth/callback，申请 profile.read、activity.write、offline_access。令牌和临时 PKCE 记录由 SDK 存入 PasswordVault。连接成功后仍默认关闭。用户选择仅自己、好友或公开并确认后才启用，公开书源标识另有独立选项。应用读取账号和应用权限，使用带 revision 的更新，不改账号总开关。授权、账号或受众发生变化后，须在本机重新确认。

阅读器首次呈现正文后创建 novreader.reading.started 实时活动，关联 novreader.book。provider_content_id 是对裁剪后书名的 UTF-8 字节计算的 SHA-256 小写十六进制。payload 仅含 title 和可选 source_id。无设备标识，不保存离线活动，不发布历史事件。后台、挂起或离开阅读器时停止心跳并尝试 DELETE，断网或进程被终止时由服务端 120 秒 TTL 收尾。45 秒心跳前重新核实权限。关闭本机分享不删除已经发布的历史，断开账号会请求撤销授权。

## 深链和公开书源

系统分享的书卡默认不附带书源，每次分享可另行选择。接收端保留旧的本地书架链接。新链接格式为 `novreader://search?title=<URL 编码的书名>[&source_id=<64 个小写十六进制字符>]`。书卡可能含作者，阅读活动不含作者。

使用「书源 → 我的书源 → 更多 → 添加公开书源」选择本机编译的六个无脚本模板之一。公开标识为 SHA-256(UTF8("novreader.public.v1" + NUL + HTTPS origin))。选择书源会让知晓目录映射的接收方识别站点。链接不携带站点地址、查询模板、脚本、正文、身份信息或进度。接收端不下载外部规则。缺少对应书源时询问是否导入，已有匹配项沿用其本地名称，仅用内置规则查询。只有同一 HTTPS 站点的唯一同名结果才尝试打开详情。不支持的书源回退到搜索页，由用户决定是否向已启用书源发送查询。

## 本地验证

- `dotnet run -c Release --project tests/NovReader.CoreTests` 通过 27/27。
- `-- --live-novreader` 使用固定的隔离 Combined 回环服务 127.0.0.1:57397，要求已注册 novreader。真实临时账号注册、PKCE、应用隐私读取和调整、两种活动发起、心跳、结束、关闭和撤销均通过。该命令仅在独立测试数据库运行，测试账号留待数据库整体回收。
- `-- --public-source` 通过公开 Gutenberg 站点查询，真实搜索得到 22 条记录，精确匹配目标并解析详情目录 1 条。其他五个站点未做可用性验收。
- VS 2017 x86 Debug 托管 UWP 构建通过。桌面与手机上的浏览器回跳、系统分享、页面交互和原位更新仍需运行时核验。
