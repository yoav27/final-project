using Npgsql; // ייבוא ספריית Npgsql לעבודה מול מסד נתונים PostgreSQL

var builder = WebApplication.CreateBuilder(args); // יצירת בונה האפליקציה וטעינת הגדרות הפרויקט

builder.Services.AddRazorPages(); // הוספת תמיכה בדפי Razor Pages
builder.Services.AddSession(); // הפעלת שירותי Session לשמירת פרטי המשתמש המחובר (כמו האימייל) בין עמודים

var app = builder.Build(); // בניית אפליקציית השרת

if (!app.Environment.IsDevelopment()) // בדיקה האם האפליקציה רצה בסביבת ייצור (Production) ולא בפיתוח
{
    app.UseExceptionHandler("/Error"); // הפניה לעמוד שגיאות כללי במקרה של תקלה בסביבת ייצור
    app.UseHsts(); // הפעלת אבטחת HSTS לחיבור מאובטח
}

app.UseHttpsRedirection(); // הפניה אוטומטית של בקשות HTTP לפרוטוקול המאובטח HTTPS

app.UseRouting(); // הפעלת מנגנון ניתוב הבקשות של האפליקציה

app.UseSession(); // הפעלת השימוש ב-Session עבור כל בקשה נכנסת (חובה למקם לפני MapRazorPages)

app.UseAuthorization(); // הפעלת מנגנון הרשאות וגישה

app.MapStaticAssets(); // מיפוי קבצים סטטיים (CSS, JavaScript ותמונות)
app.MapRazorPages() // מיפוי הנתיבים של דפי ה-Razor Pages
   .WithStaticAssets(); // קישור הקבצים הסטטיים לדפי ה-Razor

app.Run(); // הפעלת השרת והתחלת האזנה לבקשות
