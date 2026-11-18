using Microsoft.AspNetCore.Mvc; // ייבוא ספריית הבסיס של ASP.NET Core MVC
using Microsoft.AspNetCore.Mvc.RazorPages; // ייבוא ספריית העבודה עם Razor Pages
using Npgsql; // ייבוא ספריית Npgsql לתקשורת עם מסד נתונים PostgreSQL
using System.Security.Cryptography; // ייבוא ספריית הצפנה לחישוב SHA-256 עבור הסיסמה
using System.Text; // ייבוא ספריית המרת טקסט לבייטים

namespace final_project.Pages // הגדרת מרחב השמות של דפי הפרויקט
{
    public class IndexModel : PageModel // מחלקת הלוגיקה של עמוד ההתחברות
    {
        private readonly IConfiguration _configuration; // משתנה לקריאת מחרוזת החיבור מתוך appsettings.json

        public IndexModel(IConfiguration configuration) // בנאי המחלקה המקבל את הגדרות האפליקציה
        {
            _configuration = configuration; // שמירת אובייקט ההגדרות לשימוש בפעולות השרת
        }

        [BindProperty] // קישור אוטומטי של שדה האימייל מהטופס
        public string? Email { get; set; } // משתנה השומר את כתובת האימייל שהוזנה

        [BindProperty] // קישור אוטומטי של שדה הסיסמה מהטופס
        public string? Password { get; set; } // משתנה השומר את הסיסמה שהוזנה

        public string? ErrorMessage { get; set; } // משתנה להצגת הודעת שגיאה על המסך

        public void OnGet() // מתודה המופעלת בעת טעינת עמוד ההתחברות
        {
        }

        public IActionResult OnPost() // מתודה המופעלת בעת לחיצה על כפתור Log In
        {
            if (string.IsNullOrEmpty(Email) || string.IsNullOrEmpty(Password)) // בדיקה שהמשתמש מילא אימייל וסיסמה
            {
                ErrorMessage = "נא להזין אימייל וסיסמה"; // הודעת שגיאה למשתמש
                return Page(); // טעינה מחדש של הדף
            }

            string hashedPassword = ComputeSha256Hash(Password); // הצפנת הסיסמה שהוזנה ל-SHA-256 כדי להשוות לעמודת password_hash בטבלה
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור למסד הנתונים

            try // ניסיון אימות המשתמש מול טבלת users ב-PostgreSQL
            {
                using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור למסד הנתונים
                conn.Open(); // פתיחת החיבור

                string sql = "SELECT COUNT(*) FROM users WHERE email = @email AND password_hash = @passwordHash"; // שאילתה הבודקת התאמה של אימייל וסיסמה מוצפנת
                using var cmd = new NpgsqlCommand(sql, conn); // יצירת פקודת SQL
                cmd.Parameters.AddWithValue("email", Email); // הזרקת האימייל בבטחה
                cmd.Parameters.AddWithValue("passwordHash", hashedPassword); // הזרקת הסיסמה המוצפנת

                long count = (long)cmd.ExecuteScalar()!; // קבלת מספר הרשומות התואמות (1 אם נמצא משתמש, 0 אם לא)

                if (count > 0) // אם המשתמש קיים והסיסמה נכונה
                {
                    HttpContext.Session.SetString("UserEmail", Email); // שמירת האימייל של המשתמש המחובר ב-Session להצגה בדשבורד
                    return RedirectToPage("/Dashboard"); // מעבר אוטומטי לעמוד ה-Dashboard
                }

                ErrorMessage = "אימייל או סיסמה לא נכונים"; // הודעת שגיאה במידה והפרטים שגויים
                return Page(); // החזרת העמוד עם השגיאה
            }
            catch (Exception ex) // תפיסת שגיאת תקשורת מול מסד הנתונים
            {
                ErrorMessage = "שגיאת מסד נתונים: " + ex.Message; // הצגת הודעת השגיאה
                return Page(); // החזרת העמוד
            }
        }

        private static string ComputeSha256Hash(string rawData) // פונקציית עזר להמרת סיסמה רגילה למחרוזת SHA-256 הקסדצימלית
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData)); // חישוב מערך הבייטים המוצפן
            return Convert.ToHexString(bytes).ToLower(); // המרה למחרוזת אותיות קטנות התואמת לפורמט שבטבלה
        }
    }
}