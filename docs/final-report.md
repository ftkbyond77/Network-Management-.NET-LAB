# รายงานสรุปแพลตฟอร์ม

## สิ่งที่มี

| ส่วน | รายละเอียด |
|---|---|
| ตัวเก็บข้อมูล (collector) | ดักจับ packet จริงผ่าน Npcap บอกได้ว่าเป็นของโปรแกรมใด ไม่มีตัวสร้างข้อมูลจำลองแล้ว |
| เว็บ 13 หน้า | Live view อัปเดตทุกวินาที, traffic, bandwidth, การเชื่อมต่อ, สถิติ, อุปกรณ์, ความผิดปกติ โหมดสว่างและมืด ใช้บนมือถือได้ |
| สั่งดักจับจากเว็บ | ปุ่มเริ่ม/หยุดที่แถบบน และช่องพิมพ์คำสั่ง เช่น `start tcp port 443` รับเฉพาะคำสั่งที่กำหนด ไม่เปิด shell |
| ทดสอบความปลอดภัย | 11 แบบ รวม TLS certificate และ security headers เพิ่ม domain หรือ server เองได้ โดยต้องพิสูจน์ความเป็นเจ้าของก่อนทดสอบลึก |
| Security simulation | Hash, รหัสผ่านและ brute force, การเข้ารหัสและลายเซ็น, TLS/SSL, penetration test, SQL injection, XSS, phishing ทั้งหมดคำนวณในเบราว์เซอร์ ไม่ส่งอะไรออกไป |
| ความปลอดภัยของระบบ | HTTPS, ยืนยันตัวตน 2 ชั้น, เข้ารหัสกุญแจในฐานข้อมูล ดู [architecture.md](architecture.md) |
| Monitoring | OpenTelemetry, Prometheus, Grafana |
| CI/CD | Jenkins 14 ขั้น, GitHub Actions deploy พร้อมถอยกลับ |

แอป console จากบทเรียนแรกยังอยู่ และยังใช้ได้

## ไฟล์หลัก

`src/` โค้ด .NET, `frontend/network-management-ui/` เว็บ, `tests/` การทดสอบ, `deploy/` Docker, Jenkins, monitoring และสคริปต์, `.github/workflows/deploy.yml` การ deploy

## ผลทดสอบ

ทดสอบเมื่อ 31 ธันวาคม 2026

| รายการ | ผล |
|---|---|
| Unit 86, integration 51, architecture 4, Angular 38 | PASSED |
| Playwright 31 รายการ บนระบบทดสอบที่แยกออกมา (ใช้ traffic ทดสอบ) | PASSED |
| Jenkins pipeline ตั้งแต่ checkout ถึงตรวจ container | PASSED ก่อนเพิ่มปุ่มดักจับและปรับหน้าตา ยังไม่ได้รันซ้ำ (unit 85 เพราะไม่มี Npcap ใน container) |
| ดักจับจริงบน Windows (Wi-Fi) และใน container Linux | PASSED, packet หล่น 0 |
| ทดสอบ domain ภายนอก (example.com): DNS, TLS, headers, HTTP | PASSED |
| TLS 1.0/1.1 ถูกปฏิเสธ, TLS 1.2/1.3 ใช้ได้, กุญแจในฐานข้อมูลถูกเข้ารหัส | PASSED |
| สคริปต์ deploy: เวอร์ชันดี และเวอร์ชันเสียแล้วถอยกลับ | PASSED |
| ช่องโหว่ใน package (NuGet, npm) | ไม่พบ |
| พิสูจน์ความเป็นเจ้าของ domain จริงจนสำเร็จ | NOT RUN บน domain จริง (ทดสอบแล้วว่าปฏิเสธเมื่อไม่มีหลักฐาน) |
| เทียบจำนวน packet กับ Wireshark ในเวอร์ชันนี้ | NOT RUN |
| `install-collector.ps1`, `trust-certificate.ps1` | NOT RUN (ต้องใช้สิทธิ์ administrator หรือการยืนยันจาก Windows) |
| ส่ง image ขึ้น GitHub และ deploy ผ่าน GitHub Actions | NOT RUN (ต้อง push และตั้ง secrets ก่อน) |

## ข้อจำกัด

- Container บน Windows มองไม่เห็นเครือข่ายจริง ต้องรัน collector บนเครื่องโดยตรง และจะเห็นเฉพาะ traffic ของเครื่องนั้น
- ชื่อโปรแกรมมีเฉพาะบน Windows และการเชื่อมต่อที่สั้นกว่า 1 วินาทีอาจไม่มีชื่อ
- ชื่อเว็บมาจากคำตอบ DNS ที่ดักเห็น ถ้าเบราว์เซอร์ใช้ DNS แบบเข้ารหัส ช่องนี้จะว่าง
- ความผิดปกติเป็นข้อสังเกต ไม่ใช่หลักฐานว่าถูกโจมตี
- Certificate ที่ระบบสร้างเองทำให้เบราว์เซอร์เตือน จนกว่าจะรัน `trust-certificate.ps1` หรือใช้ certificate จริง
- SQL Server ใน Compose เป็นรุ่น Developer ซึ่งห้ามใช้งาน production ให้เปลี่ยนเป็น Express หรือรุ่นที่ซื้อ
- รัน API ได้ทีละ 1 ตัว
- ยังไม่ทำ: NetFlow, SNMP, การตรวจด้วย machine learning, Nmap/ZAP, การส่งแจ้งเตือนทางอีเมลหรือแชต

## สิ่งที่ควรเรียนรู้จากโปรเจกต์นี้

- **ข้อมูลเข้าเร็วกว่าประมวลผล:** `Channel` แบบจำกัดขนาดทิ้ง packet และนับไว้ แทนการกินหน่วยความจำจนล่ม ดู `CaptureWorker`
- **ส่งซ้ำได้อย่างปลอดภัย:** ทุกชุดมี `BatchId` ที่ห้ามซ้ำในฐานข้อมูล จึงส่งใหม่หลังเน็ตหลุดได้โดยยอดไม่เบิ้ล ดู `SqlTrafficStore`
- **Bandwidth = bytes ÷ เวลาที่วัดจริง:** ห้ามสมมติว่าครบ 5 วินาทีพอดี ดู `BandwidthCalculator`
- **ค่าผิดปกติ:** เทียบค่าล่าสุดกับค่าเฉลี่ยและส่วนเบี่ยงเบนมาตรฐานของ 30 นาทีก่อนหน้า ดู `TrafficSpikeDetector`
- **อย่าเชื่อข้อมูลจากเบราว์เซอร์:** การทดสอบรับแค่ชื่อเป้าหมาย ส่วนที่อยู่จริงจะตรวจซ้ำตอนเริ่มทดสอบ ดู `SecurityTestRunner` และ `AddressPolicy`
- **พิสูจน์ความเป็นเจ้าของ domain:** ให้วางค่าลับใน DNS หรือไฟล์บนเว็บ ซึ่งคนอื่นทำไม่ได้ วิธีเดียวกับที่ Let's Encrypt ใช้ ดู `SecurityTargetService`
- **ฐานข้อมูลหลุดแล้วยังไม่จบ:** กุญแจเข้ารหัสต้องอยู่คนละที่กับข้อมูล ดู `KeyEncryption`
- **รหัส 6 หลักในมือถือ:** คำนวณจากความลับร่วมกับเวลา ไม่ต้องใช้อินเทอร์เน็ต ดู `OneTimePassword`
