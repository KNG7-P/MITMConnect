<div align="center">

# 🚀 MITM Connect

**A Modern Windows Client for Automated MITM Domain Fronting**

[![Platform](https://img.shields.io/badge/Platform-Windows-blue.svg)](https://microsoft.com/windows)
[![Framework](https://img.shields.io/badge/Framework-.NET_8.0-purple.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

[🇬🇧 English](#-english) | [🇮🇷 فارسی](#-فارسی)

</div>

---

## 🇬🇧 English

### 📌 About The Project
**MITM Connect** is a modern, open-source Windows desktop application built with C# and WPF. It serves as an automated GUI and manager for the **MITM Domain Fronting** method using Xray-core. 

Instead of manually generating certificates, installing them in the Windows OS, and configuring V2rayN, this application automates the entire process. It handles the Xray background process, generates local certificates dynamically, installs them securely, and manages Windows system proxies with a single click.

### 🙏 Acknowledgments & Credits
This project is an ecosystem/wrapper built around the brilliant core concept developed by **[patterniha/MITM-DomainFronting](https://github.com/patterniha/MITM-DomainFronting)**. 

### ⚠️ Current Status & Limitations (Important)
> **Note:** This method is **NOT** a full VPN. It does not provide access to the entire blocked internet.

- **Direct Connection:** This tool operates *without* needing a VPS, Server, or Cloudflare Worker.
- **Supported Services:** Currently, it unblocks specific Google services (e.g., Google Meet, Google Drive, Google Search).
- **Unsupported Services:** YouTube (uses different video servers) and Gemini (has Iran IP bans) are **not** supported via this specific routing.
- *As soon as new services become compatible with this method, the routing configurations will be updated.*

---

## 🇮🇷 فارسی

### 📌 درباره پروژه
برنامه **MITM Connect** یک نرم‌افزار مدرن و متن‌باز ویندوزی است که با زبان C# و فریم‌ورک WPF توسعه داده شده است. هدف این برنامه، اتوماسیون و ساده‌سازی استفاده از متد **MITM Domain Fronting** بر بستر Xray-core است.

به جای اینکه درگیر مراحل طولانی ساخت سرتیفیکیت شخصی، نصب دستی آن در ویندوز و تنظیمات پیچیده نرم‌افزارهایی مثل V2rayN شوید، این برنامه تمام این کارها را با یک کلیک انجام می‌دهد. این نرم‌افزار سرتیفیکیت‌ها را به صورت خودکار می‌سازد، نصب می‌کند، هسته Xray را در پس‌زمینه مدیریت کرده و پراکسی ویندوز را تنظیم می‌کند.

### 🙏 اعتبار و تشکر (Credits)
این نرم‌افزار ویندوزی بر پایه متد، تنظیمات و تلاش توسعه‌دهندگان پروژه **[patterniha/MITM-DomainFronting](https://github.com/patterniha/MITM-DomainFronting)** ساخته شده است. 

### ⚠️ وضعیت فعلی و محدودیت‌ها (بسیار مهم)
> **توجه:** این متد قرار نیست کانفیگ شما را زنده کند یا دسترسی کامل به کل اینترنت را فراهم کند. 

- **بدون نیاز به سرور:** این روش مستقیماً و بدون نیاز به VPS یا ورکر کار می‌کند.
- **سرویس‌های در دسترس:** در حال حاضر (بهار ۱۴۰۳)، اجرای این متد فقط امکان دسترسی به سرویس‌های خاصی از گوگل (مانند Google Meet, Google Drive) را فراهم می‌کند.
- **سرویس‌های مسدود:** یوتویوب (به دلیل سرورهای اختصاصی ویدیو) و گوگل جمینای (به دلیل تحریم آی‌پی‌های ایران از سمت خود گوگل) با این روش باز **نمی‌شوند**.
- *به محض اینکه سرویس دیگری با این متد در دسترس قرار گیرد، آپدیت‌های لازم در کانفیگ انجام خواهد شد.*

### 📱 استفاده در سایر پلتفرم‌ها (اندروید/لینوکس/مک)
این برنامه (MITM Connect) مخصوص سیستم‌عامل **ویندوز** طراحی شده است. 
برای استفاده از این متد در اندروید (از طریق v2rayNG و فقط برای مرورگرها)، لینوکس یا مک، لطفاً به آموزش‌های کامل در [مخزن اصلی پترنیها](https://github.com/patterniha/MITM-DomainFronting) مراجعه کنید.

---
<div align="center">
  <i>Developed to keep the connection alive.</i>
</div>