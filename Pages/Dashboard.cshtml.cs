using Microsoft.AspNetCore.Mvc; // ייבוא ספריית הבסיס של ASP.NET Core MVC
using Microsoft.AspNetCore.Mvc.RazorPages; // ייבוא ספריית העבודה עם Razor Pages
using Npgsql; // ייבוא ספריית Npgsql לתקשורת עם מסד נתונים PostgreSQL
namespace final_project.Pages // הגדרת מרחב השמות של דפי הפרויקט
{
    public class UserFileItem // מחלקת מודל המייצגת קובץ בודד שנשלף ממסד הנתונים
    {
        public int Id { get; set; } // מזהה הקובץ במסד הנתונים
        public string FileName { get; set; } = ""; // שם הקובץ המקורי
        public string StoredFileName { get; set; } = ""; // שם הקובץ השמור בדיסק
        public string ContentType { get; set; } = ""; // סוג הקובץ
        public long FileSize { get; set; } // גודל הקובץ בבייטים
        public bool IsStarred { get; set; } // האם הקובץ מסומן בכוכב
        public DateTime UploadedAt { get; set; } // תאריך ההעלאה
        public bool IsSharedWithMe { get; set; } // האם הקובץ שותף איתי ממשתמש אחר
        public string SharedPermission { get; set; } = ""; // רמת ההרשאה (view, download, limited_view, limited_download)
        public string FormattedSize => FileSize < 1024 * 1024 // מאפיין מחושב להצגת גודל הקובץ בפורמט קריא (KB או MB)
            ? $"{(FileSize / 1024.0):F1} KB" // הצגה בקילובייטים אם קטן ממגה-בייט
            : $"{(FileSize / (1024.0 * 1024.0)):F2} MB"; // הצגה במגה-בייט אם גדול יותר
    }
    public class DashboardModel : PageModel // מחלקת הלוגיקה של דף ה-Dashboard
    {
        private readonly IConfiguration _configuration; // משתנה לקריאת מחרוזת החיבור
        private readonly IWebHostEnvironment _environment; // משתנה לאיתור נתיב תיקיית השרת לשמירת הקבצים
        public DashboardModel(IConfiguration configuration, IWebHostEnvironment environment) // בנאי המחלקה המקבל הגדרות וסביבת שרת
        {
            _configuration = configuration; // שמירת ההגדרות
            _environment = environment; // שמירת סביבת השרת
        }
        public string UserEmail { get; set; } = ""; // אימייל המשתמש המחובר
        public string CurrentUsername { get; set; } = ""; // שם המשתמש (username) המחובר
        public string UserInitials { get; set; } = ""; // ראשי תיבות לאווטאר
        public List<UserFileItem> Files { get; set; } = new(); // רשימת הקבצים של המשתמש מתוך PostgreSQL
        public long TotalBytesUsed { get; set; } // סך כל הבייטים שבשימוש
        public double UsedMegabytes => Math.Round(TotalBytesUsed / (1024.0 * 1024.0), 2); // חישוב הנפח במגה-בייט
        public int StoragePercent => TotalBytesUsed == 0 ? 0 : Math.Min(100, Math.Max(1, (int)Math.Round((TotalBytesUsed / (10.0 * 1024 * 1024 * 1024)) * 100))); // חישוב אחוז שימוש מתוך 10GB
        public IActionResult OnGet() // מתודה המופעלת בעת טעינת הדשבורד
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת האימייל מה-Session
            if (string.IsNullOrEmpty(emailFromSession)) // בדיקה אם המשתמש מחובר
            {
                return RedirectToPage("/Index"); // החזרה לעמוד ההתחברות אם אין משתמש פעיל
            }
            UserEmail = emailFromSession; // הגדרת האימייל לתצוגה
            UserInitials = UserEmail.Length >= 2 ? UserEmail.Substring(0, 2).ToUpper() : UserEmail.ToUpper(); // חיתוך 2 אותיות לאווטאר
            LoadUserFiles(); // קריאת הקבצים של המשתמש מתוך PostgreSQL
            return Page(); // הצגת העמוד
        }
        public async Task<IActionResult> OnPostUploadAsync(IFormFile uploadedFile) // מתודה המופעלת בעת העלאת קובץ מהטופס
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת אימייל המשתמש מה-Session
            if (string.IsNullOrEmpty(emailFromSession)) // וידוא שהמשתמש מחובר
            {
                return RedirectToPage("/Index"); // חזרה להתחברות אם פג תוקף ה-Session
            }
            if (uploadedFile != null && uploadedFile.Length > 0) // בדיקה שנבחר קובץ תקין
            {
                string uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads"); // הגדרת נתיב תיקיית ההעלאות בתוך wwwroot
                Directory.CreateDirectory(uploadsFolder); // יצירת התיקייה במידה והיא עדיין לא קיימת
                string uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(uploadedFile.FileName)}"; // יצירת שם קובץ ייחודי למניעת התנגשות שמות
                string filePath = Path.Combine(uploadsFolder, uniqueFileName); // הרכבת הנתיב המלא לשמירת הקובץ
                using (var stream = new FileStream(filePath, FileMode.Create)) // פתיחת זרם כתיבה לקובץ החדש בדיסק
                {
                    await uploadedFile.CopyToAsync(stream); // העתקת תוכן הקובץ שהועלה אל תיקיית השרת
                }
                string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
                using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור ל-PostgreSQL
                await conn.OpenAsync(); // פתיחת החיבור
                string sql = @"INSERT INTO files (user_email, file_name, stored_file_name, content_type, file_size) 
                               VALUES (@email, @fileName, @storedName, @contentType, @fileSize)"; // שאילתת הוספת פרטי הקובץ לטבלה
                using var cmd = new NpgsqlCommand(sql, conn); // יצירת פקודת SQL
                cmd.Parameters.AddWithValue("email", emailFromSession); // קישור הקובץ למשתמש המחובר
                cmd.Parameters.AddWithValue("fileName", uploadedFile.FileName); // שמירת השם המקורי
                cmd.Parameters.AddWithValue("storedName", uniqueFileName); // שמירת השם הייחודי בשרת
                cmd.Parameters.AddWithValue("contentType", uploadedFile.ContentType ?? "application/octet-stream"); // שמירת סוג הקובץ
                cmd.Parameters.AddWithValue("fileSize", uploadedFile.Length); // שמירת גודל הקובץ בבייטים
                await cmd.ExecuteNonQueryAsync(); // ביצוע השמירה במסד הנתונים
            }
            return RedirectToPage(); // רענון הדף להצגת הקובץ החדש מתוך מסד הנתונים
        }
        public async Task<IActionResult> OnPostShareFileAsync(int fileId, string targetUsername, string permission, int? expirationHours, string? notes) // מתודה לשיתוף קובץ אך ורק לפי Username
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת אימייל המשתמש מה-Session
            if (string.IsNullOrEmpty(emailFromSession)) return RedirectToPage("/Index"); // וידוא שהמשתמש מחובר
            if (fileId <= 0 || string.IsNullOrWhiteSpace(targetUsername)) // בדיקת תקינות הקלט
            {
                return RedirectToPage(); // חזרה לדשבורד אם הנתונים לא תקינים
            }
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
            using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור ל-PostgreSQL
            await conn.OpenAsync(); // פתיחת החיבור
            // בדיקת בעלות: לוודא שהקובץ אכן שייך למשתמש המחובר (נמצא ב-My Files שלו)
            string checkOwnerSql = "SELECT COUNT(*) FROM files WHERE id = @fileId AND LOWER(user_email) = LOWER(@senderEmail)"; // שאילתה לבדיקת בעלות על הקובץ
            using (var ownerCmd = new NpgsqlCommand(checkOwnerSql, conn)) // יצירת פקודת SQL לבדיקה
            {
                ownerCmd.Parameters.AddWithValue("fileId", fileId); // מזהה הקובץ שנבחר לשיתוף
                ownerCmd.Parameters.AddWithValue("senderEmail", emailFromSession); // אימייל המשתמש המחובר
                long isOwner = (long)(await ownerCmd.ExecuteScalarAsync())!; // בדיקה אם הקובץ שייך לשולח
                if (isOwner == 0) // אם הקובץ לא שייך למשתמש (למשל קובץ ששותף איתו)
                {
                    return RedirectToPage(); // חסימת השיתוף וחזרה לדשבורד
                }
            }
            // וידוא שטבלת shared_files קיימת
            string createTableSql = @"
                CREATE TABLE IF NOT EXISTS shared_files (
                    id SERIAL PRIMARY KEY,
                    file_id INT NOT NULL REFERENCES files(id) ON DELETE CASCADE,
                    sender_email VARCHAR(255) NOT NULL,
                    recipient_username VARCHAR(255) NOT NULL,
                    permission VARCHAR(50) NOT NULL,
                    expires_at TIMESTAMP NULL,
                    notes TEXT NULL,
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
                );";
            using (var createCmd = new NpgsqlCommand(createTableSql, conn))
            {
                await createCmd.ExecuteNonQueryAsync(); // הרצת יצירת הטבלה
            }
            // חיפוש שם המשתמש בטבלת users כדי לוודא שמשתמש זה קיים ולקחת את ה-username המדויק
            string checkUserSql = "SELECT username FROM users WHERE LOWER(username) = LOWER(@username) LIMIT 1";
            string verifiedUsername = targetUsername.Trim();
            using (var checkCmd = new NpgsqlCommand(checkUserSql, conn))
            {
                checkCmd.Parameters.AddWithValue("username", targetUsername.Trim());
                var matched = await checkCmd.ExecuteScalarAsync() as string;
                if (!string.IsNullOrEmpty(matched))
                {
                    verifiedUsername = matched; // שימוש בשם המשתמש המדויק מהמסד
                }
            }
            // חישוב מועד פקיעת התוקף במידה ונבחרה גישה לזמן מוגבל
            DateTime? expiresAt = null;
            if ((permission == "limited_view" || permission == "limited_download") && expirationHours.HasValue && expirationHours.Value > 0) // חישוב תפוגה לשתי אפשרויות הזמן המוגבל
            {
                expiresAt = DateTime.UtcNow.AddHours(expirationHours.Value); // הוספת מספר השעות שנבחרו
            }
            // הוספת רשומת השיתוף (מבוסס אך ורק על שם המשתמש של הנמען)
            string insertSql = @"
                INSERT INTO shared_files (file_id, sender_email, recipient_username, permission, expires_at, notes)
                VALUES (@fileId, @senderEmail, @recipientUsername, @permission, @expiresAt, @notes)";
            using (var insertCmd = new NpgsqlCommand(insertSql, conn))
            {
                insertCmd.Parameters.AddWithValue("fileId", fileId); // מזהה הקובץ
                insertCmd.Parameters.AddWithValue("senderEmail", emailFromSession); // אימייל השולח
                insertCmd.Parameters.AddWithValue("recipientUsername", verifiedUsername); // שם המשתמש של הנמען
                insertCmd.Parameters.AddWithValue("permission", permission ?? "view"); // הרשאת הגישה
                insertCmd.Parameters.AddWithValue("expiresAt", (object?)expiresAt ?? DBNull.Value); // מועד תפוגה אם קיים
                insertCmd.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value); // הערות אם קיימות
                await insertCmd.ExecuteNonQueryAsync(); // שמירה במסד הנתונים
            }
            return RedirectToPage(); // רענון הדף לסיום הפעולה
        }
        public IActionResult OnPostRename(int fileId, string newFileName) // מתודה לשינוי שם קובץ
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת אימייל המשתמש
            if (string.IsNullOrEmpty(emailFromSession)) return RedirectToPage("/Index"); // בדיקת התחברות
            if (fileId > 0 && !string.IsNullOrWhiteSpace(newFileName)) // בדיקת תקינות
            {
                string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
                using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור
                conn.Open(); // פתיחת חיבור
                string sql = "UPDATE files SET file_name = @newName WHERE id = @id AND user_email = @email"; // עדכון שם הקובץ של המשתמש
                using var cmd = new NpgsqlCommand(sql, conn); // יצירת פקודה
                cmd.Parameters.AddWithValue("newName", newFileName.Trim()); // השם החדש
                cmd.Parameters.AddWithValue("id", fileId); // מזהה הקובץ
                cmd.Parameters.AddWithValue("email", emailFromSession); // אימייל המשתמש לאבטחה
                cmd.ExecuteNonQuery(); // ביצוע העדכון
            }
            return RedirectToPage(); // רענון הדף
        }
        public IActionResult OnPostToggleStar(int fileId) // מתודה לעדכון סימון מועדף (כוכב) במסד הנתונים
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת אימייל המשתמש
            if (string.IsNullOrEmpty(emailFromSession)) return RedirectToPage("/Index"); // בדיקת התחברות
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
            using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור
            conn.Open(); // פתיחת חיבור
            string sql = "UPDATE files SET is_starred = NOT is_starred WHERE id = @id AND user_email = @email"; // היפוך מצב הכוכב עבור הקובץ של המשתמש
            using var cmd = new NpgsqlCommand(sql, conn); // יצירת פקודת SQL
            cmd.Parameters.AddWithValue("id", fileId); // מזהה הקובץ
            cmd.Parameters.AddWithValue("email", emailFromSession); // אימייל המשתמש
            cmd.ExecuteNonQuery(); // ביצוע העדכון
            return RedirectToPage(); // רענון הדף
        }
        public IActionResult OnPostDelete(int fileId) // מתודה למחיקת קובץ ממסד הנתונים ומהשרת
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת אימייל המשתמש
            if (string.IsNullOrEmpty(emailFromSession)) return RedirectToPage("/Index"); // בדיקת התחברות
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
            using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור
            conn.Open(); // פתיחת חיבור
            string selectSql = "SELECT stored_file_name FROM files WHERE id = @id AND user_email = @email"; // שליפת שם הקובץ הפיזי למחיקה מהדיסק
            using var selectCmd = new NpgsqlCommand(selectSql, conn); // יצירת פקודה
            selectCmd.Parameters.AddWithValue("id", fileId); // מזהה הקובץ
            selectCmd.Parameters.AddWithValue("email", emailFromSession); // אימייל המשתמש
            var storedName = selectCmd.ExecuteScalar() as string; // קבלת שם הקובץ
            if (!string.IsNullOrEmpty(storedName)) // אם הקובץ נמצא
            {
                string filePath = Path.Combine(_environment.WebRootPath, "uploads", storedName); // איתור הקובץ בדיסק
                if (System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath); // מחיקת הקובץ הפיזי מהתיקייה
                string deleteSql = "DELETE FROM files WHERE id = @id AND user_email = @email"; // מחיקת הרשומה מהטבלה
                using var deleteCmd = new NpgsqlCommand(deleteSql, conn); // יצירת פקודת מחיקה
                deleteCmd.Parameters.AddWithValue("id", fileId); // מזהה הקובץ
                deleteCmd.Parameters.AddWithValue("email", emailFromSession); // אימייל המשתמש
                deleteCmd.ExecuteNonQuery(); // ביצוע המחיקה
            }
            return RedirectToPage(); // רענון הדף
        }
        public IActionResult OnGetDownload(int fileId) // מתודה להורדת קובץ למחשב בלחיצת כפתור
        {
            var emailFromSession = HttpContext.Session.GetString("UserEmail"); // שליפת אימייל המשתמש
            if (string.IsNullOrEmpty(emailFromSession)) return RedirectToPage("/Index"); // בדיקת התחברות
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
            using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור
            conn.Open(); // פתיחת חיבור
            // איתור ה-username של המשתמש הנוכחי
            string userQuery = "SELECT username FROM users WHERE email = @email LIMIT 1";
            string currentUsername = "";
            using (var userCmd = new NpgsqlCommand(userQuery, conn))
            {
                userCmd.Parameters.AddWithValue("email", emailFromSession);
                currentUsername = userCmd.ExecuteScalar() as string ?? "";
            }
            // בדיקת הרשאה: הקובץ שייך למשתמש או שותף איתו על בסיס ה-Username (וטרם פג תוקפו)
            string sql = @"
                SELECT f.file_name, f.stored_file_name, f.content_type 
                FROM files f 
                LEFT JOIN shared_files s ON f.id = s.file_id 
                WHERE f.id = @id 
                  AND (f.user_email = @email OR (LOWER(s.recipient_username) = LOWER(@username) AND (s.expires_at IS NULL OR s.expires_at > NOW())))
                LIMIT 1";
            using var cmd = new NpgsqlCommand(sql, conn); // יצירת פקודה
            cmd.Parameters.AddWithValue("id", fileId); // מזהה הקובץ
            cmd.Parameters.AddWithValue("email", emailFromSession); // אימייל המשתמש
            cmd.Parameters.AddWithValue("username", currentUsername); // שם המשתמש
            using var reader = cmd.ExecuteReader(); // הרצת השאילתה וקריאת התוצאה
            if (reader.Read()) // אם נמצא הקובץ
            {
                string originalName = reader.GetString(0); // שם הקובץ המקורי
                string storedName = reader.GetString(1); // שם הקובץ בדיסק
                string contentType = reader.GetString(2); // סוג הקובץ
                string filePath = Path.Combine(_environment.WebRootPath, "uploads", storedName); // נתיב הקובץ המלא
                if (System.IO.File.Exists(filePath)) // וידוא שהקובץ קיים בדיסק
                {
                    return PhysicalFile(filePath, contentType, originalName); // שליחת הקובץ להורדה בדפדפן
                }
            }
            return RedirectToPage(); // חזרה לדשבורד אם הקובץ לא נמצא
        }
        private void LoadUserFiles() // מתודת עזר לשליפת כל הקבצים של המשתמש המחובר מתוך PostgreSQL
        {
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!; // שליפת מחרוזת החיבור
            using var conn = new NpgsqlConnection(connectionString); // יצירת חיבור
            conn.Open(); // פתיחת חיבור
            // וידוא שטבלת השיתוף shared_files קיימת
            string ensureTableSql = @"
                CREATE TABLE IF NOT EXISTS shared_files (
                    id SERIAL PRIMARY KEY,
                    file_id INT NOT NULL REFERENCES files(id) ON DELETE CASCADE,
                    sender_email VARCHAR(255) NOT NULL,
                    recipient_username VARCHAR(255) NOT NULL,
                    permission VARCHAR(50) NOT NULL,
                    expires_at TIMESTAMP NULL,
                    notes TEXT NULL,
                    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
                );";
            using (var ensureCmd = new NpgsqlCommand(ensureTableSql, conn))
            {
                ensureCmd.ExecuteNonQuery();
            }
            // 1. שליפת שם המשתמש (username) מתוך טבלת users
            string userQuery = "SELECT username FROM users WHERE email = @email LIMIT 1";
            using (var userCmd = new NpgsqlCommand(userQuery, conn))
            {
                userCmd.Parameters.AddWithValue("email", UserEmail);
                CurrentUsername = userCmd.ExecuteScalar() as string ?? "";
            }
            // 2. שליפת הקבצים שהמשתמש הנוכחי העלה
            string sql = @"SELECT id, file_name, stored_file_name, content_type, file_size, is_starred, uploaded_at 
                           FROM files WHERE user_email = @email ORDER BY uploaded_at DESC"; // שליפת הקבצים מהחדש לישן
            using (var cmd = new NpgsqlCommand(sql, conn)) // יצירת פקודת SQL
            {
                cmd.Parameters.AddWithValue("email", UserEmail); // סינון לפי המשתמש המחובר בלבד
                using var reader = cmd.ExecuteReader(); // ביצוע השאילתה
                while (reader.Read()) // מעבר על כל שורה שחזרה ממסד הנתונים
                {
                    var item = new UserFileItem // יצירת אובייקט קובץ והוספתו לרשימה
                    {
                        Id = reader.GetInt32(0), // קריאת מזהה הקובץ
                        FileName = reader.GetString(1), // קריאת שם הקובץ
                        StoredFileName = reader.GetString(2), // קריאת שם הקובץ בשרת
                        ContentType = reader.IsDBNull(3) ? "File" : reader.GetString(3), // קריאת סוג הקובץ
                        FileSize = reader.GetInt64(4), // קריאת גודל הקובץ
                        IsStarred = reader.GetBoolean(5), // קריאת סטטוס מועדף
                        UploadedAt = reader.GetDateTime(6), // קריאת תאריך ההעלאה
                        IsSharedWithMe = false
                    };
                    Files.Add(item); // הוספה לרשימת הקבצים שתוצג בדף
                    TotalBytesUsed += item.FileSize; // סכימת נפח האחסון הכולל של המשתמש
                }
            }
            // 3. שליפת קבצים ששותפו עם המשתמש הנוכחי על פי ה-Username בלבד
            if (!string.IsNullOrEmpty(CurrentUsername))
            {
                string sharedSql = @"
                    SELECT f.id, f.file_name, f.stored_file_name, f.content_type, f.file_size, f.is_starred, f.uploaded_at, s.permission
                    FROM files f
                    INNER JOIN shared_files s ON f.id = s.file_id
                    WHERE LOWER(s.recipient_username) = LOWER(@username)
                      AND (s.expires_at IS NULL OR s.expires_at > NOW())
                    ORDER BY s.created_at DESC";
                using var sharedCmd = new NpgsqlCommand(sharedSql, conn);
                sharedCmd.Parameters.AddWithValue("username", CurrentUsername);
                using var sharedReader = sharedCmd.ExecuteReader();
                while (sharedReader.Read())
                {
                    int fileId = sharedReader.GetInt32(0);
                    // מניעת כפילות
                    if (!Files.Any(f => f.Id == fileId))
                    {
                        var sharedItem = new UserFileItem
                        {
                            Id = fileId,
                            FileName = sharedReader.GetString(1),
                            StoredFileName = sharedReader.GetString(2),
                            ContentType = sharedReader.IsDBNull(3) ? "File" : sharedReader.GetString(3),
                            FileSize = sharedReader.GetInt64(4),
                            IsStarred = sharedReader.GetBoolean(5),
                            UploadedAt = sharedReader.GetDateTime(6),
                            IsSharedWithMe = true,
                            SharedPermission = sharedReader.IsDBNull(7) ? "view" : sharedReader.GetString(7)
                        };
                        Files.Add(sharedItem);
                    }
                }
            }
        }
    }
}