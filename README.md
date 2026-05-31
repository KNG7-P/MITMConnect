<div align="center">

<img src="MITMConnect/logo.png" width="150" alt="MITM Connect Logo">

# 🚀 MITM Connect v1.2.0

**A Modern, MVVM-Powered Windows Client for Automated MITM Domain Fronting**

[![Platform](https://img.shields.io/badge/Platform-Windows-blue.svg)](https://microsoft.com/windows)
[![Framework](https://img.shields.io/badge/Framework-.NET_8.0-purple.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Build & Release](https://github.com/patterniha/MITM-DomainFronting/actions/workflows/release.yml/badge.svg)](.github/workflows/release.yml)

[🇬🇧 English](#-english) | [🇮🇷 فارسی](#-فارسی)

</div>

---

## 🇬🇧 English

### 📌 About The Project
**MITM Connect** is a modern, open-source Windows desktop application built with C# and WPF under the MVVM architectural pattern. It serves as an automated GUI and manager for the **MITM Domain Fronting** method using Xray-core. 

Instead of manually generating certificates, installing them in the Windows OS, and configuring clients like V2rayN, this application automates the entire process. It handles the Xray background process, generates local certificates dynamically, installs them securely, and manages Windows system proxies with a single click.

### ✨ What's New in v1.2.0
- **YouTube Unblocked:** Replaced the underlying Xray base config with the optimized `v22` logic to completely resolve YouTube and media routing issues!
- **Google IP Switcher:** A new built-in toggle to bypass ISP-specific Google IP blockages dynamically.
- **Auto-Sync DNS Switcher:** Active DNS selections now seamlessly sync with the application's core configuration.
- **Redesigned UI:** A gorgeous, fully responsive dark-themed dashboard with sleek animations and rounded aesthetic borders.
- **Automated CI/CD:** Integrated GitHub Actions for automatic self-contained `.exe` Setup and Portable Release generations.
- **Under the Hood:** Migrated to a clean MVVM architecture, optimized string-building for high-speed logging without UI freezes, and crash-proof JSON parsing.

### 🙏 Acknowledgments & Credits
This project is an ecosystem/wrapper built around the brilliant core concept developed by **[patterniha/MITM-DomainFronting](https://github.com/patterniha/MITM-DomainFronting)**. 

### ⚠️ Current Status & Limitations
> **Note:** This method is **NOT** a full VPN. It does not provide access to the entire blocked internet.

- **Direct Connection:** This tool operates *without* needing a VPS, Server, or Cloudflare Worker.
- **Supported Services:** YouTube, Google Meet, Google Drive, Google Search, and several other services.
- **Unsupported Services:** Gemini (has Iran IP bans directly from Google's side) and globally blocked social media (Instagram, Telegram, etc.) are **not** supported via this specific routing.

### 🛠️ Building the Project
You can download the self-contained setup directly from the **[Releases](../../releases)** page.
If you want to build it yourself or trigger a new release:
1. Update `MITMConnect.csproj` and `mitm.iss` with the new version.
2. Tag your commit and push (e.g., `git tag v1.2.0` -> `git push origin v1.2.0`).
3. GitHub Actions will automatically build the standalone Setup `.exe` and the Portable `.zip`!

---

## 🇮🇷 فارسی

### 📌 درباره پروژه
برنامه **MITM Connect** یک نرم‌افزار مدرن و متن‌باز ویندوزی است که با زبان C# و فریم‌ورک WPF بر پایه معماری استاندارد MVVM توسعه داده شده است. هدف این برنامه، اتوماسیون و ساده‌سازی استفاده از متد **MITM Domain Fronting** بر بستر Xray-core است.

به جای اینکه درگیر مراحل طولانی ساخت سرتیفیکیت شخصی، نصب دستی آن در ویندوز و تنظیمات پیچیده نرم‌افزارها شوید، این برنامه تمام این کارها را با یک کلیک انجام می‌دهد. سرتیفیکیت‌ها خودکار ساخته و نصب می‌شوند، هسته Xray مدیریت می‌شود و پراکسی ویندوز به شکل هوشمند تنظیم می‌شود.

### ✨ ویژگی‌های جدید نسخه 1.2.0
- **رفع مشکل یوتیوب:** با استفاده از کانفیگ پایه `v22`، حالا یوتیوب و پخش رسانه‌ها کاملاً باز شده و بدون مشکل لود می‌شوند!
- **تغییردهنده آی‌پی گوگل (Google IP Switcher):** ابزاری داخلی برای دور زدن مسدودیت‌های اعمال‌شده روی آی‌پی‌های گوگل توسط اپراتورهای مختلف (مثل همراه اول).
- **همگام‌سازی هوشمند DNS:** حالا انتخاب‌های بخش دی‌ان‌اس با کانفیگ متنیِ هسته‌ی برنامه کاملاً هماهنگ است.
- **رابط کاربری جدید:** یک داشبورد فوق‌العاده زیبا با تم تاریک، انیمیشن‌های روان و طراحی مدرن با گوشه‌های گرد.
- **گیت‌هاب اکشن (CI/CD):** راه‌اندازی فرآیند خودکار؛ با هر تگ جدید، سرورهای گیت‌هاب نسخه‌های پرتابل و فایل نصبی (Setup) برنامه رو همراه با دات‌نت ۸ (Self-contained) برای دانلود کاربرها می‌سازند.
- **بهینه‌سازی‌های فنی:** معماری استاندارد MVVM، رفع کرش‌های پارس کردن JSON، و بهینه‌سازی لاگ‌ها برای جلوگیری از فریز شدن برنامه.

### 🙏 اعتبار و تشکر (Credits)
این نرم‌افزار ویندوزی بر پایه متد، تنظیمات و تلاش توسعه‌دهندگان پروژه **[patterniha/MITM-DomainFronting](https://github.com/patterniha/MITM-DomainFronting)** ساخته شده است. 

### ⚠️ وضعیت فعلی و محدودیت‌ها
> **توجه:** این متد قرار نیست کانفیگ شما را زنده کند یا دسترسی کامل به کل اینترنت را فراهم کند. 

- **بدون نیاز به سرور:** این روش مستقیماً و بدون نیاز به VPS یا ورکر کار می‌کند.
- **سرویس‌های در دسترس:** یوتیوب، گوگل میت، گوگل درایو، سرچ گوگل و تعدادی دیگر از سایت‌ها.
- **سرویس‌های مسدود:** گوگل جمینای (به دلیل تحریم آی‌پی‌های ایران از سمت خود گوگل) و شبکه‌های اجتماعی فیلتر شده (اینستاگرام، تلگرام و غیره) با این روش باز **نمی‌شوند**.

### 📱 استفاده در سایر پلتفرم‌ها (اندروید/لینوکس/مک)
این برنامه (MITM Connect) مخصوص سیستم‌عامل **ویندوز** طراحی شده است. 
برای استفاده از این متد در اندروید، لینوکس یا مک، لطفاً به آموزش‌های کامل در [مخزن اصلی پترنیها](https://github.com/patterniha/MITM-DomainFronting) مراجعه کنید.

---
<div align="center">
  <i>Developed to keep the connection alive.</i>
</div>