<div align="center">

<img src="MITMConnect/logo.png" width="150" alt="MITM Connect Logo">

# 🚀 MITM Connect

**Automated Windows Client for MITM Domain Fronting**

[![Platform](https://img.shields.io/badge/Platform-Windows-blue.svg)](https://microsoft.com/windows)
[![Framework](https://img.shields.io/badge/Framework-.NET_8.0-purple.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Build & Release](https://github.com/KNG7-P/MITMConnect/actions/workflows/release.yml/badge.svg)](.github/workflows/release.yml)

[🇬🇧 English](#-english) | [🇮🇷 فارسی](#-فارسی)

</div>

---

## 🇬🇧 English

### 📌 About The Project
**MITM Connect** is an open-source Windows desktop application designed to automate and simplify the **MITM Domain Fronting** method based on Xray-core. 

The core method was originally developed by [patterniha](https://github.com/patterniha/MITM-DomainFronting) and integrated into Xray-core. The manual setup for this method is typically complex and lengthy. MITM Connect automates the entire configuration process, including background service execution, local certificate generation, system trust store installation, and system proxy management, reducing the operation to a single click.

### ⚙️ How It Works
The underlying method operates by forging the identity of the target server to receive unencrypted data from the client's browser, which is then securely forwarded to the actual server using a spoofed SNI (Server Name Indication). 

To accomplish this seamlessly, the application requests **Administrator Privileges** upon execution. This access is strictly utilized to:
- 🔑 Generate and securely install a self-signed Root CA into the Windows Trust Store.
- 🌐 Modify Windows system proxy settings.
- ⚙️ Manage the Xray-core background process and associated network adapters.

### ⚠️ Capabilities and Limitations
> **Disclaimer:** This tool is not a traditional VPN and does not grant unrestricted access to the entire internet. It does not revitalize blocked configurations.

| Feature | Description |
| :--- | :--- |
| **Direct Connection** | Facilitates direct access to specific services without the need for an external server, VPS, or Cloudflare Worker. |
| **Accessible Services** | As of current configurations (May 2026), this method provides access to YouTube, Instagram, WhatsApp, Facebook, Reddit, and several platforms hosted behind Fastly. |
| **Future Support** | Configurations will be actively updated as new services become compatible with this method. |

### 🖥️ Platform Availability
This specific graphical client is designed exclusively for **Windows**. 
However, the underlying MITM Domain Fronting method is platform-agnostic and can be configured manually on Linux, macOS, and Android (without root). For instructions on other operating systems, refer to the [upstream repository](https://github.com/patterniha/MITM-DomainFronting).

---

## 🇮🇷 فارسی

### 📌 درباره پروژه
**MITM Connect** یک نرم‌افزار متن‌باز ویندوزی است که با هدف اتوماسیون و ساده‌سازی استفاده از متد **MITM Domain Fronting** بر بستر Xray-core توسعه یافته است.

متد اصلی ابتدا توسط [پترنیها](https://github.com/patterniha/MITM-DomainFronting) توسعه داده شد و سپس به هسته Xray اضافه گردید. تنظیم اولیه این متد به صورت دستی مراحل نسبتاً طولانی و پیچیده‌ای دارد. این نرم‌افزار تمام فرآیندها از جمله اجرای سرویس پس‌زمینه، ساخت گواهینامه (Certificate) محلی، نصب آن در سیستم‌عامل و تنظیم پراکسی ویندوز را به صورت خودکار انجام داده و فرآیند را به یک کلیک (روشن/خاموش) تقلیل می‌دهد.

### ⚙️ نحوه کارکرد و دسترسی‌ها
نحوه کارکرد این متد به این صورت است که ابتدا هویت سرور اصلی را جعل می‌کند تا دیتای غیررمزنگاری‌شده را از مرورگر دریافت کند، سپس با یک SNI جعلی آن را به سرور اصلی می‌فرستد.

برای اجرای صحیح این فرآیند، برنامه در هنگام اجرا نیازمند **دسترسی ادمین (Administrator)** است. این دسترسی منحصراً برای موارد زیر استفاده می‌شود:
- 🔑 ساخت و نصب امنِ گواهینامه ریشه (Root CA) در ویندوز.
- 🌐 تغییر تنظیمات پراکسی سیستم.
- ⚙️ مدیریت هسته Xray و کنترل آداپتورهای شبکه در پس‌زمینه.

### ⚠️ قابلیت‌ها و محدودیت‌ها
> **توجه:** این متد قرار نیست کانفیگ‌های از کار افتاده‌ی شما را زنده کند یا دسترسی کامل به کل اینترنت را فراهم سازد.

| قابلیت | توضیحات |
| :--- | :--- |
| **اتصال مستقیم** | این روش باعث می‌شود برخی سرویس‌های خاص به طور مستقیم (بدون نیاز به سرور مجازی، VPS یا حتی ورکر) در دسترس قرار گیرند. |
| **سرویس‌های پشتیبانی‌شده** | در حال حاضر (خرداد ۱۴۰۵)، اجرای این متد امکان دسترسی به یوتیوب، اینستاگرام، واتس‌اپ، فیسبوک، ردیت و برخی سایت‌های پشت شبکه Fastly را فراهم می‌کند. |
| **پشتیبانی‌های آینده** | به محض اینکه هر سرویس دیگری با این متد در دسترس قرار گیرد، آپدیت‌های لازم در فایل‌های پیکربندی برنامه انجام خواهد شد. |

### 🖥️ پلتفرم‌های تحت پوشش
این کلاینت گرافیکی (MITM Connect) منحصراً برای سیستم‌عامل **ویندوز** توسعه داده شده است.
با این حال، متد اصلی وابسته به سیستم‌عامل نیست و بر روی ویندوز، لینوکس، مک و اندروید (بدون نیاز به روت) قابل اجراست. برای استفاده از این متد در سایر پلتفرم‌ها به صورت دستی، به آموزش‌های [مخزن اصلی پروژه](https://github.com/patterniha/MITM-DomainFronting) مراجعه فرمایید.

---
<div align="center">
  <i>Developed to automate and simplify MITM Domain Fronting routing.</i>
</div>