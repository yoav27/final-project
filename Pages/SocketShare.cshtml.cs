using Microsoft.AspNetCore.Mvc.RazorPages; // יבוא המרחב של Razor Pages עבור המחלקה PageModel
using System; // יבוא מחלקות יסוד של מערכת .NET כגון מחרוזות וחלוקת בייטים
using System.Net; // יבוא מחלקות לניהול כתובות IP ונקודות קצה ברשת
using System.Net.Sockets; // יבוא המחלקות הראשיות לניהול תקשורת Sockets (TCP/UDP)
using System.Text; // יבוא מחלקות להמרת טקסט למערך בייטים ולהיפך (UTF-8)

namespace final_project.Pages // הגדרת מרחב השמות המקומי של הפרויקט
{
    public class SocketShareModel : PageModel // הגדרת מחלקת המודל עבור דף ה-Socket שאינה קורשת מ-PageModel
    {
        public string ServerStatus { get; set; } = "המערכת מוכנה להפעלה"; // משתנה לשמירת הסטטוס שיוצג בדף ה-HTML

        public void OnGet() // מתודה שמופעלת אוטומטית כשהמשתמש ניגש לדף בבקשת HTTP GET
        { // פתיחת בלוק המתודה
            // כרגע אין לוגיקה בטעינת העמוד הראשונית
        } // סגירת בלוק המתודה

        public void OnPostRunSocketDemo() // מתודה שמופעלת בלחיצה על כפתור ההדגמה בטופס (HTTP POST)
        { // פתיחת בלוק המתודה
            try // פתיחת בלוק תפיסת שגיאות למניעת קריסת האפליקציה בזמן תקשורת רשת
            { // פתיחת בלוק ה-try
                IPAddress ipAddress = IPAddress.Loopback; // הגדרת כתובת ה-IP המקומית של המחשב (127.0.0.1)
                int port = 5000; // הגדרת מספר הפורט שדרכו תתבצע התקשורת
                IPEndPoint localEndPoint = new IPEndPoint(ipAddress, port); // יצירת אובייקט נקודת קצה המשלב IP ופורט

                Socket listener = new Socket(ipAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp); // יצירת Socket חדש מסוג TCP
                listener.Bind(localEndPoint); // שיוך ה-Socket לכתובת ולפורט שהגדרנו
                listener.Listen(10); // הגדרת ה-Socket כמקשיב לחיבורים נכנסים (עד 10 בתור)

                Socket sender = new Socket(ipAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp); // יצירת Socket נוסף שישמש כלקוח ששולח את הנתונים
                sender.Connect(localEndPoint); // התחברות של הלקוח לשרת המקשיב

                Socket handler = listener.Accept(); // השרת מאשר ומקבל את החיבור הנכנס מהלקוח

                string messageToSend = "Hello from Socket Client!"; // המחרוזת שאנו רוצים לשלוח דרך ה-Socket
                byte[] msgBytes = Encoding.UTF8.GetBytes(messageToSend); // המרת מחרוזת הטקסט למערך בייטים
                sender.Send(msgBytes); // שליחת הבייטים משרת/לקוח השולח דרך רשת ה-Socket

                byte[] buffer = new byte[1024]; // הגדרת חוצץ (Buffer) בגודל 1024 בייטים לקבלת הנתונים
                int bytesReceived = handler.Receive(buffer); // קבלת הבייטים שהגיעו לשרת ושמירת הכמות שנתקבלה
                string receivedMessage = Encoding.UTF8.GetString(buffer, 0, bytesReceived); // המרת הבייטים בחזרה למחרוזת טקסט

                ServerStatus = "הודעה התקבלה בהצלחה דרך Socket TCP: " + receivedMessage; // עדכון הודעת הסטטוס להצגה במסך

                sender.Shutdown(SocketShutdown.Both); // סגירת ערוץ השליחה והקבלה של הלקוח
                sender.Close(); // שחרור משאבי ה-Socket של הלקוח
                handler.Shutdown(SocketShutdown.Both); // סגירת ערוץ השליחה והקבלה של השרת
                handler.Close(); // שחרור משאבי ה-Socket של החיבור
                listener.Close(); // סגירת ה-Socket המקשיב הראשי
            } // סגירת בלוק ה-try
            catch (Exception ex) // תפיסת שגיאות במידה והתרחשה תקלה בתקשורת ה-Socket
            { // פתיחת בלוק ה-catch
                ServerStatus = "שגיאה בתקשורת Sockets: " + ex.Message; // שמירת הודעת השגיאה במשתנה הסטטוס
            } // סגירת בלוק ה-catch
        } // סגירת בלוק המתודה OnPostRunSocketDemo
    } // סגירת בלוק המחלקה
}
