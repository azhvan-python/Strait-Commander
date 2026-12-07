using System;
using System.Collections.Generic;
using System.Text;
using RTLTMPro;
using UnityEngine;

namespace StraitCommander.Command
{
    /// <summary>Persian labels and readable right-to-left alignment for the prototype's IMGUI screens.</summary>
    public static class PersianUi
    {
        static Font regularFont, semiBoldFont;
        static readonly HashSet<string> RequestedGlyphStrings = new HashSet<string>();

        // RTLTMPro handles Arabic shaping and bidirectional flow for IMGUI labels.
        static readonly FastStringBuilder RtlOutput = new FastStringBuilder(RTLSupport.DefaultBufferSize);

        /// <summary>Loads the current Vazirmatn UI fonts, with the original project fonts as fallback.</summary>
        public static Font UiFont(bool emphasis = false)
        {
            if (regularFont == null)
            {
                regularFont = Resources.Load<Font>("Fonts/Vazirmatn-UI-Regular");
                if (regularFont == null) regularFont = Resources.Load<Font>("Fonts/Vazirmatn-Regular");
            }
            if (semiBoldFont == null)
            {
                semiBoldFont = Resources.Load<Font>("Fonts/Vazirmatn-UI-SemiBold");
                if (semiBoldFont == null) semiBoldFont = Resources.Load<Font>("Fonts/Vazirmatn-SemiBold");
            }
            Font selected = emphasis ? (semiBoldFont != null ? semiBoldFont : regularFont) : regularFont;
            return selected;
        }

        static readonly Dictionary<string, string> Words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "traffic_map.json could not be loaded. Check the Console.", "فایل نقشهٔ ترافیک بارگذاری نشد؛ پنجرهٔ خطاها را بررسی کنید." },
            { "COMMAND  -  Vessel inspection chain (prototype)", "فرماندهی ــ روند بازرسی کشتی" },
            { "1 Detection", "۱ شناسایی" }, { "2 Radio warning", "۲ اخطار رادیویی" }, { "3 Inspection", "۳ بازرسی" }, { "4 Decision", "۴ تصمیم‌گیری" }, { "5 Consequences", "۵ پیامدها" },
            { "CASE FILE", "پرونده" }, { "Vessel:", "کشتی:" }, { "(tanker)", "(نفتکش)" }, { "Operator:", "شرکت بهره‌بردار:" }, { "Declared cargo:", "محمولهٔ اظهارشده:" },
            { "Radar / report flags:", "نشانه‌های رادار و گزارش:" }, { "Cargo does not match manifest", "محموله با بارنامه مطابقت ندارد" }, { "Abnormal route", "مسیر غیرعادی" }, { "AIS switched off", "سامانهٔ شناسایی خاموش است" },
            { "Evidence on file:", "مدارک ثبت‌شده:" }, { "(justification ", "(درصد توجیه:" }, { "Radio: no response.", "رادیو: پاسخی دریافت نشد." }, { "Radio: vessel replies that cargo and route are as declared.", "رادیو: کشتی محموله و مسیر اعلام‌شده را تأیید کرد." },
            { "Step 1: a suspicious vessel was flagged. Warn it by radio before acting.", "مرحلهٔ ۱: کشتی مشکوکی شناسایی شده است. پیش از اقدام، از طریق رادیو به آن اخطار دهید." },
            { "Send radio warning", "ارسال اخطار رادیویی" }, { "no answer.", "پاسخی نداد." }, { "vessel answers it is compliant.", "کشتی اعلام کرد که تخلفی نکرده است." },
            { "Step 3: dispatch an inspection team. It takes time and carries risk.", "مرحلهٔ ۳: گروه بازرسی را اعزام کنید. بازرسی زمان‌بر است و خطر دارد." },
            { "Quick inspection", "بازرسی سریع" }, { " h, lower detection)", " ساعت، احتمال کشف کمتر)" }, { "Thorough inspection", "بازرسی کامل" }, { " h, delays traffic)", " ساعت، موجب تأخیر ترافیک)" }, { "Skip inspection and decide now", "رد بازرسی و تصمیم‌گیری" },
            { "No inspection was done.", "بازرسی انجام نشد." }, { "Team report: evidence of a violation found.", "گزارش گروه: شواهد تخلف پیدا شد." }, { "Team report: inconclusive.", "گزارش گروه: نتیجه قطعی نیست." }, { "Team report: nothing found.", "گزارش گروه: موردی پیدا نشد." }, { "The radio claim was false.", "اظهار رادیویی نادرست بود." }, { "(A boarding incident occurred.)", "(هنگام سوارشدن به کشتی حادثه‌ای رخ داد.)" },
            { "Step 4: final decision.\n", "مرحلهٔ ۴: تصمیم نهایی.\n" }, { "Release", "آزادسازی" }, { "Fine", "جریمه" }, { "Detain / seize", "توقیف / مصادره" },
            { "The vessel WAS guilty (", "کشتی متخلف بود (" }, { ", severity ", "، شدت تخلف " }, { ").", ")." }, { "The vessel was INNOCENT.", "کشتی بی‌گناه بود." }, { "Step 5: consequences applied.\n", "مرحلهٔ ۵: پیامدها اعمال شد.\n" },
            { "Traffic  ", "ترافیک  " }, { "Security  ", "امنیت  " }, { "Environment  ", "محیط‌زیست  " }, { "Reputation  ", "اعتبار  " }, { "Next alert", "هشدار بعدی" },
            { "Inspection (", "بازرسی (" }, { "): ", "): " }, { "boarding incident!", "حادثه هنگام سوارشدن!" }, { "Decision: ", "تصمیم: " }, { " on ", " دربارهٔ کشتی " }, { "REPORT LOG", "گزارش رویدادها" }, { "INDICATORS", "شاخص‌ها" },
            { "Traffic Flow", "جریان ترافیک" }, { "Smuggling risk", "خطر قاچاق" }, { "Pollution risk", "خطر آلودگی" }, { "Insurance cost", "هزینهٔ بیمه" }, { "Oil volatility", "نوسان قیمت نفت" }, { "Evidence waiting for next case:", "مدارک ذخیره‌شده برای پروندهٔ بعد:" }, { "+1 evidence (test)", "+۱ مدرک (آزمایشی)" },
            { "Patrol mission delivered ", "مأموریت گشت " }, { " evidence item(s).", " مدرک تحویل داد." }, { "--- New alert: ", "--- هشدار جدید: " }, { " (evidence on file: ", " (مدارک ثبت‌شده: " },
            { "DAY ", "روز " }, { "PAUSE", "توقف" }, { "AT SEA  ", "در دریا  " }, { "WAITING  ", "در انتظار  " }, { "DONE TODAY  ", "تکمیل‌شده امروز  " },
            { "INDICATORS  (change today)", "شاخص‌ها (تغییرات امروز)" }, { "Security", "امنیت" }, { "Reputation", "اعتبار" }, { "Insurance x", "بیمه ×" }, { "    Oil volatility x", "    نوسان نفت ×" },
            { "EVENT LOG", "گزارش رویدادها" }, { "waiting", "در انتظار" }, { "in service", "در حال خدمت" }, { "Ring colour on ports = inspection policy", "رنگ حلقهٔ بندر نشان‌دهندهٔ سطح بازرسی است" },
            { "Click a port, lane or ship", "برای انتخاب، روی بندر، مسیر یا کشتی کلیک کنید" }, { "Ports and the checkpoint: set inspection policy.\nLanes: close or reopen. Drag = pan, wheel = zoom.", "بندرها و ایست بازرسی: تعیین سطح بازرسی.\nمسیرها: بستن یا بازکردن. کشیدن = جابه‌جایی، چرخ ماوس = بزرگ‌نمایی." },
            { "Inspection checkpoint", "ایست بازرسی" }, { "Oil terminal", "پایانهٔ نفتی" }, { "Port", "بندر" }, { "Entry / exit point", "نقطهٔ ورود / خروج" }, { "Waypoint", "نقطهٔ مسیر" }, { "(placeholder)", "(نمونه)" }, { "Ships enter and leave the strait here.", "کشتی‌ها از این نقطه وارد تنگه می‌شوند یا آن را ترک می‌کنند." },
            { "Berths in use", "اسکله‌های در حال استفاده" }, { "Ships queuing", "کشتی‌های در صف" }, { "Average wait", "میانگین انتظار" }, { "Inspections", "تعداد بازرسی‌ها" }, { "Violations caught", "تخلف‌های کشف‌شده" }, { "Innocent ships stopped", "کشتی‌های بی‌گناه متوقف‌شده" }, { "INSPECTION POLICY", "سطح بازرسی" },
            { "Light", "سبک" }, { "Standard", "معمولی" }, { "Strict", "سخت‌گیرانه" },
            { "Fast clearance, few checks. Traffic flows, but smuggling and pollution risk grow.", "عبور سریع و بازرسی کم؛ ترافیک روان است اما خطر قاچاق و آلودگی افزایش می‌یابد." }, { "Balanced checks and delays.", "تعادل میان بازرسی و تأخیر." }, { "Many checks: safer and cleaner, but ships queue and shippers lose trust.", "بازرسی‌های بیشتر: امنیت و پاکیزگی بهتر، اما صف کشتی‌ها طولانی و اعتماد شرکت‌ها کمتر می‌شود." },
            { "Shipping lane", "مسیر کشتیرانی" }, { "Ships sailing it", "کشتی‌های در مسیر" }, { "Speed (congestion)", "سرعت (با توجه به ازدحام)" }, { "Length", "طول" }, { "Status", "وضعیت" }, { "CLOSED", "بسته" }, { "open", "باز" }, { "Reopen lane (both ways)", "بازکردن مسیر (دوطرفه)" }, { "Close lane (both ways)", "بستن مسیر (دوطرفه)" }, { "Ships reroute if they can; otherwise they wait.", "کشتی‌ها در صورت امکان مسیر جایگزین می‌روند؛ در غیر این صورت منتظر می‌مانند." },
            { "From", "مبدأ" }, { "To", "مقصد" }, { "Calling at", "توقف در" }, { "(passing through)", "(عبوری)" }, { "State", "وضعیت" }, { "Sailing", "در حال حرکت" },  { "Queued", "در صف" }, { "Serving", "در حال خدمت" }, { "Done", "تکمیل‌شده" }, { "Time lost", "زمان ازدست‌رفته" }, { "Inspected", "بازرسی‌شده" }, { "yes", "بله" }, { "no", "خیر" }, { "Result", "نتیجه" }, { "VIOLATION FOUND", "تخلف کشف شد" },
             { " REPORT", " ــ گزارش روزانه" }, { "Ships completed", "کشتی‌های عبورکرده" }, { "Average delay", "میانگین تأخیر" }, { "Inspections / violations caught", "بازرسی‌ها / تخلف‌های کشف‌شده" }, { "Continue", "ادامه" }, { "THE STRAIT HAS FAILED", "تنگه از کار افتاد" }, { "Traffic flow collapsed.", "جریان ترافیک متوقف شد." }, { "Security collapsed.", "امنیت فروپاشید." }, { "The environment collapsed.", "وضعیت محیط‌زیست بحرانی شد." }, { " An indicator reached zero.", " یکی از شاخص‌ها به صفر رسید." }, { "Tip: do not close the strait for long, and balance inspections.", "پیشنهاد: مسیر تنگه را طولانی‌مدت نبندید و سطح بازرسی را متعادل نگه دارید." }, { "Restart", "شروع دوباره" },
            { "Persian Gulf (inner entry)", "ورودی داخلی خلیج فارس" }, { "Gulf waypoint A", "نقطهٔ مسیر خلیج فارس الف" }, { "Gulf waypoint B", "نقطهٔ مسیر خلیج فارس ب" }, { "Gulf waypoint C", "نقطهٔ مسیر خلیج فارس پ" }, { "Strait west approach", "آبراه غربی تنگه" }, { "Strait checkpoint", "ایست بازرسی تنگه" }, { "Strait east approach", "آبراه شرقی تنگه" }, { "Gulf of Oman (outer entry)", "ورودی بیرونی دریای عمان" }, { "Bandar Abbas", "بندرعباس" }, { "Qeshm", "قشم" }, { "Lengeh", "بندر لنگه" }, { "Oil terminal A", "پایانهٔ نفتی الف" }, { "Oil terminal B", "پایانهٔ نفتی ب" },
            { "Tanker", "نفتکش" }, { "Container ship", "کشتی کانتینری" }, { "Bulk carrier", "کشتی فله‌بر" }, { "IRAN", "ایران" }, { "ARABIAN PENINSULA", "شبه‌جزیرهٔ عربستان" }, { "PERSIAN GULF", "خلیج فارس" }, { "STRAIT OF HORMUZ", "تنگهٔ هرمز" }, { "GULF OF OMAN", "دریای عمان" }, { "SCHEMATIC MAP - NOT TO SCALE", "نقشهٔ شماتیک ــ بدون مقیاس" },
            { "Excessive action for this case", "اقدام بیش از حد در این پرونده" }, { "Action against an innocent vessel", "اقدام علیه کشتی بی‌گناه" }, { "external reaction, reputation -", "واکنش بیرونی، کاهش اعتبار " }, { " (evidence justified ", " (توجیه‌شده با مدارک: " }, { "% of it).", "٪)" }, { "Well-justified enforcement: reputation +", "اقدام مستدل: افزایش اعتبار " }, { "Boarding incident: security -", "حادثهٔ سوارشدن: کاهش امنیت " }, { ", reputation -", "، کاهش اعتبار " }, { "Inspection took ", "بازرسی " }, { " h and delayed traffic.", " ساعت طول کشید و ترافیک را به تأخیر انداخت." }, { "Leniency: the vessel was guilty (", "سهل‌گیری: کشتی متخلف بود (" }, { "Smuggling", "قاچاق" }, { "Pollution", "آلودگی" }, { " risk +", "، افزایش خطر " }, { ", security -", "، کاهش امنیت " }, { "Correct release: traffic keeps flowing.", "آزادسازی درست: جریان ترافیک ادامه دارد." },
            { "DAY", "روز" }, { " h", " ساعت" }, { " nm", " مایل دریایی" }, { " nm.", " مایل دریایی." }, { " x", " ×" },  
            { "Crude oil", "نفت خام" },  { "refined fuel", "سوخت پالایش‌شده" }, { "naphtha", "نفتا" }, { "bunker fuel", "سوخت کشتی" },
            { "Meridian Dawn", "سپیدهٔ نصف‌النهار" }, { "Silver Current", "جریان نقره‌ای" }, { "Northern Tide", "جزرومد شمالی" }, { "Amber Horizon", "افق کهربایی" }, { "Coral Reach", "کرانهٔ مرجانی" }, { "Blue Anchorage", "لنگرگاه آبی" }, { "Oceanic Freight Co.", "باربری اقیانوسی" }, { "Harbor Star Shipping", "کشتیرانی ستارهٔ بندر" }, { "Westwind Marine", "دریاپیمای باد غربی" }, { "Blue Line Carriers", "ناوگان خط آبی" },
            { "W/S Throttle    A/D Rudder    Space Brake    F Loudhailer    V Fire missile    L Searchlight    X Radar zoom    M Mute    Esc Abort", "W/S گاز    A/D سکان    Space ترمز    F بلندگو    V شلیک موشک    L نورافکن    X بزرگ‌نمایی رادار    M قطع صدا    Esc خروج" },
            { "SEARCH  -  identify the reported vessel", "جست‌وجو ــ شناور گزارش‌شده را شناسایی کنید" }, { "Get within ", "به فاصلهٔ " }, { " m, slow below ", " متر نزدیک شوید، سرعت را به کمتر از " }, { " km/h and hold position.", " کیلومتر بر ساعت برسانید و کنار شناور بمانید." }, { "Reported area: ", "محدودهٔ گزارش‌شده: " }, { " m, ", " متر، " }, { "behind you", "پشت سر شما" }, { "ahead", "روبرو" }, { " right", " راست" }, { " left", " چپ" }, { "      Checked: ", "      بررسی‌شده: " },
            { "SUSPECT  ", "شناور مشکوک  " }, { "PRESSURE ", "فشار " }, { "below 20: can escape", "کمتر از ۲۰: امکان فرار" }, { ": surrenders", ": تسلیم می‌شود" }, { "km/h", "کیلومتر بر ساعت" }, { "THR", "گاز" }, { "LOUDHAILER", "بلندگو" }, { "SEARCHLIGHT", "نورافکن" }, { "HOLD  ", "مهار  " }, { " s", " ثانیه" }, { "RADAR  ", "رادار  " }, { " m   [X]", " متر   [X]" }, { "IDENTIFYING  ", "در حال شناسایی  " }, { "Decoy stopped: reputation lost", "شناور غیرنظامی متوقف شد: اعتبار کاهش یافت" },
            { "Cast off and leave the harbor through the gap between the breakwater and the pier. ", "حرکت کنید و از شکاف میان موج‌شکن و اسکله خارج شوید. " }, { "ALERT: an unidentified vessel was reported inside the yellow area on the radar. Approach the vessels there, slow down and hold position next to each one to identify it.", "هشدار: حضور یک شناور ناشناس در محدودهٔ زرد رادار گزارش شده است. به شناورها نزدیک شوید، سرعت را کم کنید و برای شناسایی کنار هرکدام بمانید." },
            { "The searchlight is only available at night.", "نورافکن فقط شب‌ها در دسترس است." }, { "Identify a vessel first: get within ", "ابتدا شناور را شناسایی کنید؛ به فاصلهٔ " }, { "Loudhailer recharging", "بلندگو در حال آماده‌سازی است" }, { "Suspect is ", "فاصله تا شناور مشکوک " }, { "Warning issued", "اخطار صادر شد" }, { "Kowsar missiles depleted.", "موشک‌های کوثر تمام شده‌اند." }, { "Launcher reloading.", "پرتابگر در حال آماده‌سازی است." }, { "Target is no longer a valid lock.", "هدف دیگر قابل قفل‌کردن نیست." }, { "Target is outside missile range (2,200 m).", "هدف خارج از برد موشک (۲۲۰۰ متر) است." }, { "Kowsar away — tracking target!", "موشک کوثر شلیک شد؛ در حال تعقیب هدف!" }, { "Missile hit the decoy. Civilian engagement penalty!", "موشک به شناور غیرنظامی خورد؛ جریمهٔ آسیب به غیرنظامی!" }, { "Direct hit! Suspect pressure increased.", "اصابت مستقیم! فشار بر شناور مشکوک افزایش یافت." },
            { "Evidence logged (", "مدرک ثبت شد (" }, { "Vessel disabled!", "شناور از کار افتاد!" }, { "SUSPECT", "شناور مشکوک" }, { "PRESSURE", "فشار" }, { "OUTCOME", "نتیجه" }, { "STOPPED", "متوقف شد" }, { "ESCAPED", "گریخت" }, { "TIMEOUT", "پایان زمان" }, { "ABORTED", "لغو شد" }, { "SCORE", "امتیاز" }, { "DAMAGE", "آسیب" }, { "INCIDENTS", "حوادث" }, { "EVIDENCE", "مدارک" }, { "Mission complete", "پایان مأموریت" },
            { "Traffic collapsed.", "جریان ترافیک متوقف شد." }, { " report is ready.", " آماده است." }, { "inspection policy set to ", "سطح بازرسی به «" }, { "Lane ", "مسیر " }, { " CLOSED.", " بسته شد." }, { " reopened.", " دوباره باز شد." }, { " caught - ", " توقیف شد ــ " }, { "smuggling.", "قاچاق." }, { "illegal discharge.", "تخلیهٔ غیرمجاز آلاینده." },
            { "Cut-off maneuver!", "مانور سد مسیر!" }, { "Vessel identified: ordinary traffic, nothing suspicious.", "شناور شناسایی شد: ترافیک عادی است و مورد مشکوکی دیده نشد." }, { "This vessel shows suspicious indicators and is moving off. Follow it.", "این شناور نشانه‌های مشکوکی دارد و در حال دورشدن است؛ آن را تعقیب کنید." }, { "SUSPICIOUS VESSEL CONFIRMED! It has spotted you and is fleeing. Stop it!", "شناور مشکوک تأیید شد! شما را دیده و در حال فرار است؛ متوقفش کنید!" }, { "Slow down below ", "سرعت را به کمتر از " }, { " km/h to identify this vessel.", " کیلومتر بر ساعت کاهش دهید تا شناور شناسایی شود." }, { "Collision with target!", "برخورد با شناور هدف!" }, { "Collision with civilian vessel!", "برخورد با شناور غیرنظامی!" }, { "Unsafe pass near civilian vessel", "عبور خطرناک از کنار شناور غیرنظامی" }, { "Entered forbidden waters! Reputation penalty.", "وارد منطقهٔ ممنوعه شدید؛ اعتبار کاهش یافت." }, { "Leaving patrol area", "در حال خروج از محدودهٔ گشت" }, { "Contact with the harbor structure!", "برخورد با سازهٔ بندر!" },
            { "TIME", "زمان" }, { "KOWSAR", "کوثر" }, { "READY  [F]", "آماده  [F]" }, { "recharging", "در حال آماده‌سازی" }, { "ON  [L]", "روشن  [L]" }, { "off  [L]", "خاموش  [L]" }, { "night only", "فقط شب" }, { "CLEAR", "بررسی‌شده" },
            { "TARGET STOPPED", "شناور هدف متوقف شد" }, { "TARGET ESCAPED", "شناور هدف گریخت" }, { "TIME'S UP", "زمان تمام شد" }, { "MISSION ABORTED", "مأموریت لغو شد" }, { "It was a decoy. Reputation penalty.", "شناور غیرنظامیِ فریب‌دهنده بود؛ اعتبار کاهش یافت." }, { "The vessel was held under control.", "شناور تحت کنترل قرار گرفت." }, { "The suspect reached open waters.", "شناور مشکوک به آب‌های آزاد رسید." }, { "The suspect got away.", "شناور مشکوک فرار کرد." }, { "The reported vessel was never identified.", "شناور گزارش‌شده شناسایی نشد." }, { "Patrol vessel disabled.", "شناور گشتی از کار افتاد." }, { "Mission cancelled.", "مأموریت لغو شد." }, { "Duration", "مدت‌زمان" }, { "Ship damage", "آسیب شناور" }, { "Evidence items", "تعداد مدارک" }, { "Civilian incidents", "حوادث غیرنظامی" }, { "Forbidden waters entries", "ورود به منطقهٔ ممنوعه" }, { "Press  R  to restart", "برای شروع دوباره R را بزنید" },
            { "Quick", "سریع" }, { "Thorough", "کامل" }, { "Skip", "ردکردن" }, { "NotInspected", "بازرسی‌نشده" }, { "Inconclusive", "نامشخص" }, { "Violation", "تخلف" }, { "Clean", "سالم" }, { "Detain", "توقیف" }, { "Radio warning sent: ", "اخطار رادیویی ارسال شد: " }, { "!!! An indicator reached zero: you lose (PROPOSED rule).", "!!! یکی از شاخص‌ها به صفر رسید؛ شکست خوردید." },
            { "Strait watch begins. All inspection policies are Standard.", "گشت تنگه آغاز شد. همهٔ سیاست‌های بازرسی روی حالت معمولی هستند." }, { "Heavy delays: ships lost on average ", "تأخیر سنگین: کشتی‌ها به‌طور میانگین " }, { "Long queue at ", "صف طولانی در " }, { "innocent vessel(s) were stopped for inspection.", " شناور بی‌گناه برای بازرسی متوقف شدند." }, { "Smuggling risk is high. Consider stricter inspection.", "خطر قاچاق بالاست؛ سطح بازرسی را افزایش دهید." }, { "Pollution risk is high. Check discharge controls.", "خطر آلودگی بالاست؛ کنترل تخلیهٔ آلاینده‌ها را بررسی کنید." },
        };

        static readonly string[] Keys;
        static PersianUi()
        {
            Words.Add("MISSION BRIEFING", "\u062e\u0644\u0627\u0635\u0647\u0654 \u0645\u0623\u0645\u0648\u0631\u06cc\u062a");
            Words.Add("Leave through the harbor passage between the pier and breakwater. A suspicious vessel was reported in the yellow radar area. Identify nearby vessels: approach, slow down, and hold alongside each one.",
                "\u0627\u0632 \u06af\u0630\u0631\u06af\u0627\u0647 \u0645\u06cc\u0627\u0646 \u0627\u0633\u06a9\u0644\u0647 \u0648 \u0645\u0648\u062c\u200c\u0634\u06a9\u0646 \u062e\u0627\u0631\u062c \u0634\u0648\u06cc\u062f. \u062d\u0636\u0648\u0631 \u06cc\u06a9 \u0634\u0646\u0627\u0648\u0631 \u0645\u0634\u06a9\u0648\u06a9 \u062f\u0631 \u0645\u062d\u062f\u0648\u062f\u0647\u0654 \u0632\u0631\u062f \u0631\u0627\u062f\u0627\u0631 \u06af\u0632\u0627\u0631\u0634 \u0634\u062f\u0647 \u0627\u0633\u062a. \u0628\u0631\u0627\u06cc \u0634\u0646\u0627\u0633\u0627\u06cc\u06cc\u060c \u0628\u0647 \u0634\u0646\u0627\u0648\u0631\u0647\u0627 \u0646\u0632\u062f\u06cc\u06a9 \u0634\u0648\u06cc\u062f\u060c \u0633\u0631\u0639\u062a \u0631\u0627 \u06a9\u0645 \u06a9\u0646\u06cc\u062f \u0648 \u0686\u0646\u062f \u0644\u062d\u0638\u0647 \u06a9\u0646\u0627\u0631 \u0647\u0631\u06a9\u062f\u0627\u0645 \u0628\u0645\u0627\u0646\u06cc\u062f.");
            Words.Add("A suspicious vessel was reported in the yellow radar area. Identify nearby vessels: approach, slow down, and hold alongside each one.",
                "\u062d\u0636\u0648\u0631 \u06cc\u06a9 \u0634\u0646\u0627\u0648\u0631 \u0645\u0634\u06a9\u0648\u06a9 \u062f\u0631 \u0645\u062d\u062f\u0648\u062f\u0647\u0654 \u0632\u0631\u062f \u0631\u0627\u062f\u0627\u0631 \u06af\u0632\u0627\u0631\u0634 \u0634\u062f\u0647 \u0627\u0633\u062a. \u0628\u0631\u0627\u06cc \u0634\u0646\u0627\u0633\u0627\u06cc\u06cc\u060c \u0628\u0647 \u0634\u0646\u0627\u0648\u0631\u0647\u0627 \u0646\u0632\u062f\u06cc\u06a9 \u0634\u0648\u06cc\u062f\u060c \u0633\u0631\u0639\u062a \u0631\u0627 \u06a9\u0645 \u06a9\u0646\u06cc\u062f \u0648 \u0686\u0646\u062f \u0644\u062d\u0638\u0647 \u06a9\u0646\u0627\u0631 \u0647\u0631\u06a9\u062f\u0627\u0645 \u0628\u0645\u0627\u0646\u06cc\u062f.");
            Words.Add("W/S Throttle  \u00b7  A/D Rudder  \u00b7  Space Brake", "W/S \u06af\u0627\u0632  \u00b7  A/D \u0641\u0631\u0645\u0627\u0646  \u00b7  Space \u062a\u0631\u0645\u0632");
            Words.Add("F Loudhailer  \u00b7  V Missile  \u00b7  L Searchlight  \u00b7  X Radar  \u00b7  M Mute  \u00b7  Esc Abort", "F \u0628\u0644\u0646\u062f\u06af\u0648  \u00b7  V \u0645\u0648\u0634\u06a9  \u00b7  L \u0646\u0648\u0631\u0627\u0641\u06a9\u0646  \u00b7  X \u0631\u0627\u062f\u0627\u0631  \u00b7  M \u0635\u062f\u0627  \u00b7  Esc \u062e\u0631\u0648\u062c");
            Words.Add("W/S Throttle  \u00b7  A/D Rudder  \u00b7  Space Brake  \u00b7  F Loudhailer  \u00b7  V Missile  \u00b7  L Searchlight  \u00b7  X Radar  \u00b7  M Mute  \u00b7  Esc Abort",
                "W/S گاز  \u00b7  A/D سکان  \u00b7  Space ترمز  \u00b7  F بلندگو  \u00b7  V موشک  \u00b7  L نورافکن  \u00b7  X رادار  \u00b7  M صدا  \u00b7  Esc خروج");
            Words.Add("TEST TARGET", "هدف آزمایشی");
            Words.Add("Cruising", "در حال حرکت");
            Words.Add("Alerted", "هوشیار");
            Words.Add("Evading", "در حال گریز");
            Words.Add("Panicking", "وحشت‌زده");
            Words.Add("Surrendered", "تسلیم‌شده");
            Words.Add("HDG", "سمت");
            Words.Add("MISSION DATA", "داده‌های مأموریت");
            Words.Add("VESSEL SPEED", "سرعت شناور");
            Words.Add("ESCAPE RISK  ·  20", "خطر فرار  ·  ۲۰");
            Words.Add("SURRENDER  ·  ", "تسلیم  ·  ");

            // Mission HUD and radar labels that were previously drawn without localization.
            Words["Move into open water, then search the yellow area. Approach each vessel slowly to identify it."] = "به آب‌های آزاد بروید و محدودهٔ زرد را جست‌وجو کنید. برای شناسایی، آرام به هر شناور نزدیک شوید.";
            Words["Search the yellow area. Approach each vessel slowly to identify it."] = "محدودهٔ زرد را جست‌وجو کنید. برای شناسایی، آرام به هر شناور نزدیک شوید.";
            Words["SEARCH  -  identify the reported vessel"] = "جست‌وجو  ــ شناور گزارش‌شده را شناسایی کنید";
            Words["Checked: "] = "بررسی‌شده: ";
            Words["behind you"] = "پشت سر شما";
            Words["ahead"] = "روبرو";
            Words["right"] = "راست";
            Words["left"] = "چپ";
            Words["Reported area: "] = "محدودهٔ گزارش‌شده: ";
            Words["Get within "] = "به فاصلهٔ ";
            Words[" m, slow below "] = " متر برسید، سرعت را به کمتر از ";
            Words[" km/h and hold position."] = " کیلومتر بر ساعت کاهش دهید و ثابت بمانید.";
            Words["PRESSURE  "] = "فشار  ";
            Words["THR"] = "گاز";
            Words["KM/H"] = "کیلومتر/ساعت";
            Words["LOUDHAILER"] = "بلندگو";
            Words["SEARCHLIGHT"] = "نورافکن";
            Words["HOLD  "] = "توقف  ";
            Words["LAND"] = "خشکی";
            Words["SEA"] = "دریا";
            Words["RADAR  "] = "رادار  ";
            Words["IDENTIFYING  "] = "در حال شناسایی  ";
            Words["SUSPECT  "] = "شناور مشکوک  ";
            Words["RESTART  [R]"] = "شروع دوباره  [R]";
            Words["Decoy stopped: reputation lost"] = "شناور فریب‌دهنده متوقف شد؛ اعتبار کاهش یافت";
            Words["Duration"] = "مدت مأموریت";
            Words["Ship damage"] = "آسیب شناور";
            Words["Evidence items"] = "تعداد مدارک";
            Words["Civilian incidents"] = "حوادث غیرنظامی";
            Words["Forbidden waters entries"] = "ورود به منطقهٔ ممنوعه";

            var keys = new List<string>(Words.Keys);
            keys.Sort((a, b) => b.Length.CompareTo(a.Length));
            Keys = keys.ToArray();
        }

        public static string Translate(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            for (int i = 0; i < Keys.Length; i++) value = value.Replace(Keys[i], Words[Keys[i]]);
            string display = ContainsPersian(value) ? ShapeForDisplay(value) : value;
            RequestUiGlyphs(display);
            return display;
        }

        // Unity's legacy IMGUI uses dynamic font atlases. Explicitly request the
        // Arabic presentation glyphs produced by ShapeForDisplay so they are not
        // intermittently missing/clipped on the first frame or at smaller sizes.
        static void RequestUiGlyphs(string display)
        {
            if (string.IsNullOrEmpty(display)) return;
            if (!RequestedGlyphStrings.Add(display)) return;
            if (RequestedGlyphStrings.Count > 512) RequestedGlyphStrings.Clear();
            if (regularFont == null || semiBoldFont == null) UiFont();
            RequestGlyphs(regularFont, display);
            RequestGlyphs(semiBoldFont, display);
        }

        static void RequestGlyphs(Font font, string display)
        {
            if (font == null) return;
            int[] sizes = { 13, 16, 17, 18, 20, 21, 28, 30, 36 };
            for (int i = 0; i < sizes.Length; i++)
            {
                try { font.RequestCharactersInTexture(display, sizes[i], FontStyle.Normal); }
                catch { /* A non-dynamic imported font may not support runtime glyph requests. */ }
            }
        }

        static string ShapeForDisplay(string text)
        {
            var output = new StringBuilder(text.Length + 8);
            int start = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != '\n' && text[i] != '\r') continue;
                output.Append(ShapeLine(text.Substring(start, i - start)));
                if (i < text.Length) output.Append(text[i]);
                start = i + 1;
            }
            return output.ToString();
        }

        static string ShapeLine(string line)
        {
            RtlOutput.Clear();
            RTLSupport.FixRTL(line, RtlOutput, farsi: true, fixTextTags: true, preserveNumbers: true);
            // IMGUI has no TMP RTL layout pass, so keep the package's visual-order buffer as-is.
            return RtlOutput.ToString();
        }

        static bool IsArabicPresentation(char c)
        {
            return (c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF');
        }

        public static bool ContainsPersian(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value) if ((c >= '\u0600' && c <= '\u06ff') || IsArabicPresentation(c)) return true;
            return false;
        }
    }
}
