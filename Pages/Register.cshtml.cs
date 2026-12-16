using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages; // ייבוא מחלקת הבסיס PageModel
// ייבוא הספרייה לחיבור ומעבר נתונים מול בסיס הנתונים PostgreSQL
using Npgsql; // ייבוא ספריית Npgsql לעבודה מול מסד הנתונים
// ייבוא ספריות מובנות ב-.NET עבור הצפנה, בדיקת תווים והמרת מחרוזות
using System.Security.Cryptography; // ייבוא אלגוריתם הגיבוב SHA-256
using System.Text; // ייבוא מחלקות להמרת טקסט לבייטים ו-StringBuilder
namespace final_project.Pages // הגדרת מרחב השמות של דפי הפרויקט
{
    public class RegisterModel : PageModel // מחלקת הלוגיקה השרתית של עמוד ההרשמה
    {
        // משתנה פרטי לשמירת תצורת המערכת (לקריאת קובץ appsettings.json)
        private readonly IConfiguration _configuration; // שדה לקריאת הגדרות החיבור למסד
        // הזרקת התלות (Dependency Injection) של IConfiguration דרך ה-Constructor
        public RegisterModel(IConfiguration configuration) // בנאי המחלקה
        {
            _configuration = configuration; // שמירת אובייקט ההגדרות לשימוש בפעולות השרת
        }
        // שדות הטופס - Attribute ה-BindProperty מאפשר לקבל את הקלטים מה-HTML באופן אוטומטי
        [BindProperty] // קישור אוטומטי לשדה השם המלא מהטופס
        public string FullName { get; set; } = string.Empty; // משתנה השומר את השם המלא שהוזן
        [BindProperty] // קישור אוטומטי לשדה שם המשתמש מהטופס
        public string Username { get; set; } = string.Empty; // משתנה השומר את שם המשתמש הייחודי שהוזן
        [BindProperty] // קישור אוטומטי לשדה האימייל מהטופס
        public string Email { get; set; } = string.Empty; // משתנה השומר את כתובת האימייל שהוזנה
        [BindProperty] // קישור אוטומטי לשדה הסיסמה מהטופס
        public string Password { get; set; } = string.Empty; // משתנה השומר את הסיסמה שהוזנה
        // משתנה להצגת הודעות שגיאה למשתמש במידת הצורך
        public string ErrorMessage { get; set; } = string.Empty; // מחרוזת להודעת שגיאה אדומה בדף
        // מתודה הפועלת בעת טעינת הדף (בקשת GET)
        public void OnGet() // מופעלת בפתיחת עמוד ההרשמה
        {
        }
        // מתודה הפועלת בעת שליחת הטופס (בקשת POST)
        public IActionResult OnPost() // מופעלת בלחיצה על כפתור Sign Up
        {
            // בדיקה האם הנתונים שהוזנו בטופס תואמים את חוקי ה-Validation
            if (!ModelState.IsValid) // אם יש שגיאת ולידציה בסיסית במודל
            {
                return Page(); // נשארים באותו הדף ומציגים את השגיאה
            }
            // ניקוי רווחים מיותרים מתחילת וסוף השדות
            string cleanFullName = FullName.Trim(); // ניקוי רווחים מהשם המלא
            string cleanUsername = Username.Trim(); // ניקוי רווחים משם המשתמש
            string cleanEmail = Email.Trim(); // ניקוי רווחים מכתובת האימייל
            // בדיקה שכל השדות אינם ריקים לאחר הניקוי
            if (string.IsNullOrEmpty(cleanFullName) || string.IsNullOrEmpty(cleanUsername) || string.IsNullOrEmpty(cleanEmail))
            {
                ErrorMessage = "נא למלא את כל שדות החובה"; // הצגת הודעה אם שדה ריק
                return Page(); // עצירת ההרשמה והחזרת העמוד
            }
            // 1. בדיקת תקינות הסיסמה מול כל דרישות האבטחה בצד השרת
            string? passwordError = ValidatePassword(Password); // קריאה לפונקציית בדיקת חוזק הסיסמה
            if (!string.IsNullOrEmpty(passwordError)) // אם הסיסמה לא עמדה באחד הכללים
            {
                ErrorMessage = passwordError; // שמירת סיבת הכישלון להצגה למשתמש
                return Page(); // עצירת ההרשמה והחזרת הדף
            }
            try // ניסיון בדיקה ושמירה מול מסד הנתונים PostgreSQL
            {
                // 2. שליפת מחרוזת החיבור (Connection String) מתוך קובץ appsettings.json
                string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // קבלת פרטי החיבור למסד
                // 3. יצירת חיבור לשרת PostgreSQL בעזרת NpgsqlConnection
                using (var conn = new NpgsqlConnection(connectionString)) // שימוש ב-using לסגירה אוטומטית של החיבור
                {
                    // פתיחת החיבור אקטיבית מול מסד הנתונים
                    conn.Open(); // פתיחת ערוץ התקשורת ל-PostgreSQL
                    // בדיקה 1: האם שם המשתמש כבר תפוס (ללא תלות באותיות גדולות/קטנות)
                    string checkUsernameSql = "SELECT COUNT(*) FROM users WHERE LOWER(username) = LOWER(@username)"; // שאילתה לבדיקת כפילות שם משתמש
                    using (var checkUserCmd = new NpgsqlCommand(checkUsernameSql, conn)) // יצירת פקודת SQL לבדיקה
                    {
                        checkUserCmd.Parameters.AddWithValue("@username", cleanUsername); // הזרקת שם המשתמש בבטחה למניעת SQL Injection
                        long existingUsers = (long)checkUserCmd.ExecuteScalar()!; // קבלת כמות המשתמשים עם שם זהה
                        if (existingUsers > 0) // אם כבר קיים משתמש עם אותו שם
                        {
                            ErrorMessage = "יש מישהו שנקרא כך, אנא בחר שם משתמש אחר"; // הודעה ברורה למשתמש
                            return Page(); // החזרת הדף ללא שמירה במסד
                        }
                    }
                    // בדיקה 2: האם כתובת האימייל כבר קיימת במערכת
                    string checkEmailSql = "SELECT COUNT(*) FROM users WHERE LOWER(email) = LOWER(@email)"; // שאילתה לבדיקת כפילות אימייל
                    using (var checkEmailCmd = new NpgsqlCommand(checkEmailSql, conn)) // יצירת פקודת SQL לבדיקה
                    {
                        checkEmailCmd.Parameters.AddWithValue("@email", cleanEmail); // הזרקת האימייל בבטחה
                        long existingEmails = (long)checkEmailCmd.ExecuteScalar()!; // קבלת כמות המשתמשים עם אימייל זהה
                        if (existingEmails > 0) // אם האימייל כבר רשום במערכת
                        {
                            ErrorMessage = "כתובת אימייל זו כבר רשומה במערכת"; // הצגת הודעת שגיאה מתאימה
                            return Page(); // החזרת הדף ללא שמירה במסד
                        }
                    }
                    // 4. הצפנת הסיסמה שהקליד המשתמש באמצעות פונקציית SHA-256
                    string hashedPassword = HashPassword(Password); // גיבוב הסיסמה לפני שמירה במסד
                    // שאילתת SQL מאובטחת המשתמשת בפרמטרים למניעת SQL Injection
                    string sql = "INSERT INTO users (full_name, username, email, password_hash) VALUES (@fullName, @username, @email, @password)";
                    // יצירת אובייקט הפקודה להרצה על ה-Connection
                    using (var cmd = new NpgsqlCommand(sql, conn))
                    {
                        // השמת הערכים הפרמטריים מתוך השדות בטופס
                        cmd.Parameters.AddWithValue("@fullName", cleanFullName); // שמירת השם המלא
                        cmd.Parameters.AddWithValue("@username", cleanUsername); // שמירת שם המשתמש הייחודי
                        cmd.Parameters.AddWithValue("@email", cleanEmail); // שמירת האימייל
                        cmd.Parameters.AddWithValue("@password", hashedPassword); // שמירת הסיסמה המוצפנת בלבד
                        // הרצת הפקודה מול מסד הנתונים
                        cmd.ExecuteNonQuery(); // הוספת הרשומה לטבלת users
                    }
                }
                // לאחר רישום מוצלח, מעבירים את המשתמש לדף ההתחברות (Index)
                return RedirectToPage("/Index"); // מעבר למסך ההתחברות
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23505") // תפיסת שגיאת כפילות (Unique Violation) ישירות מ-PostgreSQL
            {
                // גיבוי למקרה שאילוץ ה-Unique במסד נזרק בעת ההוספה
                if (pgEx.ConstraintName != null && pgEx.ConstraintName.Contains("username")) // בדיקה אם השגיאה נגרמה משם משתמש כפול
                {
                    ErrorMessage = "יש מישהו שנקרא כך, אנא בחר שם משתמש אחר"; // הודעה ייעודית לשם משתמש תפוס
                }
                else // אחרת הכפילות היא באימייל
                {
                    ErrorMessage = "כתובת אימייל זו כבר רשומה במערכת"; // הודעה ייעודית לאימייל תפוס
                }
                return Page(); // החזרת הדף עם ההודעה
            }
            catch (Exception ex) // תפיסת שגיאות כלליות בזמן ריצה
            {
                // הצגת הודעת שגיאה במקרה של תקלה מול השרת או המסד
                ErrorMessage = "אירעה שגיאה בעת ההרשמה: " + ex.Message; // שמירת פרטי השגיאה להצגה
                return Page(); // החזרת הדף עם הודעת השגיאה
            }
        }
        /// <summary>
        /// בדיקת תקינות הסיסמה לפי כללי האבטחה הנדרשים:
        /// 1. אורך של 6 תווים ומעלה
        /// 2. אות גדולה אחת לפחות באנגלית (A-Z)
        /// 3. תו מיוחד אחד לפחות (כולל ?, !, @, #, $, %, * וכו')
        /// 4. איסור על שימוש בתו | (קו מפריד)
        /// </summary>
        private static string? ValidatePassword(string password) // פונקציה המחזירה הודעת שגיאה או null אם תקין
        {
            if (string.IsNullOrEmpty(password) || password.Length < 6) // בדיקת אורך מינימלי של 6 תווים
            {
                return "הסיסמה חייבת להכיל 6 תווים ומעלה"; // החזרת שגיאת אורך
            }
            if (password.Contains('|')) // בדיקה שהסיסמה אינה מכילה את התו האסור |
            {
                return "חל איסור על שימוש בתו | (קו מפריד) בסיסמה"; // החזרת שגיאת תו אסור
            }
            if (!password.Any(c => c >= 'A' && c <= 'Z')) // בדיקה שיש לפחות אות גדולה אחת באנגלית (A-Z)
            {
                return "הסיסמה חייבת לכלול אות גדולה אחת לפחות באנגלית (A-Z)"; // החזרת שגיאת אות גדולה
            }
            if (!password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c) && c != '|')) // בדיקה שיש לפחות סימן מיוחד אחד (כולל ?) שאינו רווח או |
            {
                return "הסיסמה חייבת לכלול סימן מיוחד אחד לפחות (כגון !, @, #, $, ?, %, *)"; // החזרת שגיאת סימן מיוחד
            }
            return null; // הסיסמה עומדת בכל הדרישות ולכן מוחזר null
        }
        /// <summary>
        /// פונקציית עזר פרטית להצפנת מחרוזת באמצעות אלגוריתם SHA-256.
        /// </summary>
        private static string HashPassword(string rawData) // המרת סיסמה גלויה למחרוזת מוצפנת
        {
            using (SHA256 sha256Hash = SHA256.Create()) // יצירת מופע של אלגוריתם SHA-256
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(rawData)); // המרה לבייטים וחישוב הגיבוב
                StringBuilder builder = new StringBuilder(); // אובייקט לבניית המחרוזת הסופית
                for (int i = 0; i < bytes.Length; i++) // מעבר על כל הבייטים שחושבו
                {
                    builder.Append(bytes[i].ToString("x2")); // המרת כל בייט לתו הקסדצימלי באורך 2 תווים
                }
                return builder.ToString(); // החזרת מחרוזת הגיבוב הסופית באורך 64 תווים
            }
        }
    }
}