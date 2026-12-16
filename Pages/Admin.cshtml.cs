using Microsoft.AspNetCore.Mvc; // ייבוא תמיכה ב-IActionResult ושימוש ב-asp-page-handler
using Microsoft.AspNetCore.Mvc.RazorPages; // ייבוא מחלקות בסיס לניהול Razor Pages
using Npgsql; // ייבוא הספרייה הרשמית לתקשורת ושאילתות מול PostgreSQL
using System.Security.Cryptography; // ייבוא ספריית הצפנה לחישוב SHA-256 עבור הסיסמה
using System.Text; // ייבוא ספריית המרת מחרוזת למערך בייטים
namespace final_project.Pages // הגדרת מרחב השמות של דפי הפרויקט
{
    // מחלקת ה-Model המנהלת את הנתונים, האבטחה והלוגיקה השרתית של דף הניהול
    public class AdminModel : PageModel
    {
        // האימייל היחיד המורשה להיכנס למערכת הניהול (ניתן לשנות לפי הצורך)
        private const string AllowedAdminEmail = "yoavnasimov@gmail.com";
        // משתנה לקריאת מחרוזת החיבור מתוך ההגדרות (במקום לשמור סיסמה גלויה בקוד)
        private readonly IConfiguration _configuration;
        // בנאי המחלקה המקבל את אובייקט ההגדרות של האפליקציה
        public AdminModel(IConfiguration configuration)
        {
            _configuration = configuration; // שמירת אובייקט ההגדרות לשימוש בפעולות המסד
        }
        // שדה אימייל הקלט מתוך חלונית ההתחברות למנהל
        [BindProperty]
        public string? InputEmail { get; set; }
        // שדה סיסמת הקלט מתוך חלונית ההתחברות למנהל
        [BindProperty]
        public string? InputPassword { get; set; }
        // דגל המציין האם המשתמש הנוכחי מאומת כמנהל מערכת
        public bool IsAdminAuthenticated { get; set; }
        // משתנה לשמירת הודעת שגיאה להצגה בחלונית ההתחברות
        public string? ErrorMessage { get; set; }
        // משתנה לאחסון סך כל המשתמשים הרשומים במערכת
        public int TotalUsers { get; set; }
        // משתנה לשמירת סוג מסד הנתונים לתצוגה בלשונית הסטטוס
        public string DatabaseType { get; set; } = "PostgreSQL";
        // משתנה לשמירת מצב החיבור האמיתי מול מסד הנתונים
        public string DatabaseStatus { get; set; } = "לא מחובר";
        // רשימת המשתמשים האחרונים שנשלפו ממסד הנתונים להצגה בטבלה
        public List<UserModel> RecentUsers { get; set; } = new List<UserModel>();
        // מתודה המופעלת אוטומטית בעת כניסה לדף בבקשת HTTP GET
        public void OnGet()
        {
            // בדיקת אישור חד-פעמי שהגיע מיד אחרי התחברות מוצלחת או מחיקת משתמש
            bool allowOnce = TempData["AllowAdminOnce"] as string == "true";
            if (allowOnce && HttpContext.Session.GetString("IsAdmin") == "true")
            {
                IsAdminAuthenticated = true; // פתיחת הפאנל להצגה הנוכחית
                LoadDataFromDatabase(); // שליפת כמות המשתמשים ורשימת המשתמשים מ-PostgreSQL
            }
            else
            {
                // בכל כניסה חדשה ל-/Admin או רענון דף (F5) -> איפוס והצגת חלונית הסיסמה מחדש
                HttpContext.Session.Remove("IsAdmin");
                IsAdminAuthenticated = false;
            }
        }
        // מתודה המופעלת בעת שליחת טופס ההתחברות בחלונית ה-Admin
        public IActionResult OnPostAdminLogin()
        {
            // בדיקה שהשדות מלאים ושהאימייל שהוזן תואם בדיוק לאימייל המנהל המורשה
            if (string.IsNullOrWhiteSpace(InputEmail) ||
                string.IsNullOrWhiteSpace(InputPassword) ||
                !string.Equals(InputEmail.Trim(), AllowedAdminEmail, StringComparison.OrdinalIgnoreCase))
            {
                IsAdminAuthenticated = false; // חסימת הגישה
                ErrorMessage = "Access Denied: You do not have permission"; // הודעת שגיאה באנגלית
                return Page(); // השארת חלונית ההתחברות פתוחה עם ההודעה
            }
            try
            {
                // שליפת מחרוזת החיבור מהגדרות המערכת
                string connectionString = _configuration.GetConnectionString("DefaultConnection")!;
                // חישוב גיבוב SHA-256 לסיסמה שהוזנה לצורך השוואה מול המסד
                string hashedPassword = ComputeSha256Hash(InputPassword);
                using (var conn = new NpgsqlConnection(connectionString)) // יצירת חיבור מאובטח למסד
                {
                    conn.Open(); // פתיחת החיבור מול PostgreSQL
                    // שאילתה עם פרמטרים לבדיקת התאמת האימייל והסיסמה המוצפנת בטבלת users
                    string sql = "SELECT COUNT(*) FROM users WHERE LOWER(email) = LOWER(@email) AND password_hash = @passwordHash";
                    using (var cmd = new NpgsqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("email", InputEmail.Trim()); // הזרקת האימייל בבטחה
                        cmd.Parameters.AddWithValue("passwordHash", hashedPassword); // הזרקת גיבוב הסיסמה
                        long count = (long)cmd.ExecuteScalar()!; // קבלת כמות ההתאמות
                        if (count > 0) // אם נמצאה התאמה מלאה לאימייל ולסיסמה
                        {
                            HttpContext.Session.SetString("IsAdmin", "true"); // שמירת אישור כניסה למנהל ב-Session לפעולות בתוך הדף
                            HttpContext.Session.SetString("UserEmail", InputEmail.Trim()); // שמירת אימייל המנהל ב-Session
                            TempData["AllowAdminOnce"] = "true"; // אישור חד-פעמי לפתיחת הדף מיד אחרי ההתחברות
                            return RedirectToPage(); // רענון הדף להצגת לוח הניהול
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // לוג שגיאה במקרה של בעיית תקשורת מול מסד הנתונים
                Console.WriteLine($"Admin login error: {ex.Message}");
                IsAdminAuthenticated = false;
                ErrorMessage = "Database connection error while verifying login";
                return Page();
            }
            // במקרה שהסיסמה שגויה
            IsAdminAuthenticated = false;
            ErrorMessage = "Access Denied: You do not have permission";
            return Page();
        }
        // מתודה להתנתקות ממצב הניהול והחזרת מסך הנעילה
        public IActionResult OnPostAdminLogout()
        {
            HttpContext.Session.Remove("IsAdmin"); // מחיקת הרשאת הניהול מה-Session
            TempData.Remove("AllowAdminOnce"); // הסרת האישור החד-פעמי
            return RedirectToPage(); // טעינה מחדש של הדף (שיציג שוב את חלונית הכניסה)
        }
        // מתודה למחיקת משתמש מהמערכת בלחיצת כפתור
        public IActionResult OnPostDelete(int id)
        {
            // בדיקת הגנה: חסימת מחיקה ישירה למי שאינו מנהל מאומת ב-Session
            if (HttpContext.Session.GetString("IsAdmin") != "true")
            {
                return RedirectToPage(); // החזרה לחלונית ההתחברות
            }
            try
            {
                string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
                using (var conn = new NpgsqlConnection(connectionString)) // יצירת חיבור ל-PostgreSQL
                {
                    conn.Open(); // פתיחת החיבור
                    // מחיקת המשתמש לפי ID, תוך מניעת מחיקה עצמית של חשבון המנהל
                    string deleteQuery = "DELETE FROM users WHERE id = @id AND LOWER(email) <> LOWER(@adminEmail)";
                    using (var cmd = new NpgsqlCommand(deleteQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id); // מזהה המשתמש למחיקה
                        cmd.Parameters.AddWithValue("@adminEmail", AllowedAdminEmail); // הגנה על חשבון המנהל
                        cmd.ExecuteNonQuery(); // ביצוע המחיקה במסד הנתונים
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deleting user: {ex.Message}"); // הדפסת שגיאה במקרה של כשל
            }
            TempData["AllowAdminOnce"] = "true"; // השארת הגישה לפאנל מיד אחרי פעולת המחיקה
            return RedirectToPage(); // רענון הטבלה והנתונים בדף
        }
        // מתודת עזר להצפנת טקסט גלוי למחרוזת SHA-256 הקסדצימלית
        private static string ComputeSha256Hash(string rawData)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData)); // חישוב הבייטים המוצפנים
            return Convert.ToHexString(bytes).ToLower(); // המרה לאותיות קטנות התואמות למסד
        }
        // מתודת עזר לשליפת נתוני המשתמשים וסטטוס החיבור מ-PostgreSQL
        private void LoadDataFromDatabase()
        {
            try
            {
                string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
                using (var conn = new NpgsqlConnection(connectionString)) // יצירת חיבור למסד
                {
                    conn.Open(); // פתיחת החיבור
                    DatabaseStatus = "מחובר תקין"; // עדכון סטטוס החיבור בעקבות הצלחת ההתחברות
                    // 1. שליפת כמות המשתמשים הכוללת בטבלה
                    string countQuery = "SELECT COUNT(*) FROM users";
                    using (var cmdCount = new NpgsqlCommand(countQuery, conn))
                    {
                        TotalUsers = Convert.ToInt32(cmdCount.ExecuteScalar()); // המרת התוצאה למספר שלם
                    }
                    // 2. שליפת 10 המשתמשים האחרונים שנרשמו מהחדש לישן
                    string usersQuery = "SELECT id, full_name, username, email FROM users ORDER BY id DESC LIMIT 10";
                    using (var cmdUsers = new NpgsqlCommand(usersQuery, conn))
                    {
                        using (var reader = cmdUsers.ExecuteReader()) // הפעלת הקורא למעבר על השורות
                        {
                            while (reader.Read()) // קריאת כל שורה שהוחזרה
                            {
                                int userId = reader.GetInt32(0); // מזהה המשתמש
                                string userFullName = reader.IsDBNull(1) ? "—" : reader.GetString(1); // שם מלא
                                string userUsername = reader.IsDBNull(2) ? "—" : reader.GetString(2); // שם משתמש
                                string userEmail = reader.IsDBNull(3) ? "—" : reader.GetString(3); // אימייל
                                // הוספת אובייקט המשתמש לרשימה שתוצג בדף
                                RecentUsers.Add(new UserModel
                                {
                                    Id = userId,
                                    FullName = userFullName,
                                    Username = userUsername,
                                    Email = userEmail
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DatabaseStatus = "שגיאה בחיבור"; // עדכון סטטוס שגיאה לתצוגה בממשק
                Console.WriteLine($"Error reading from PostgreSQL: {ex.Message}"); // הדפסת פרטי השגיאה לקונסול
            }
        }
    }
    // מחלקת מודל המייצגת שורת משתמש בודדת בטבלת הניהול
    public class UserModel
    {
        public int Id { get; set; } // מזהה ייחודי
        public string FullName { get; set; } = string.Empty; // שם מלא
        public string Username { get; set; } = string.Empty; // שם משתמש
        public string Email { get; set; } = string.Empty; // כתובת אימייל
    }
}