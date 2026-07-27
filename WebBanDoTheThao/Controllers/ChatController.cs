using System;
using System.Linq;
using System.Web.Mvc;
using WebBanDoTheThao.Models;

namespace WebBanDoTheThao.Controllers
{
    public class ChatController : Controller
    {
        WebBanDoTheThaoEntities db = new WebBanDoTheThaoEntities();

        // GET: Chat
        public ActionResult Index(int? orderId)
        {
            if (Session["login"] == null && Session["user"] == null && Session["admin"] == null)
                return RedirectToAction("Login", "Home");

            string currentUser = null;
            string otherUser = null;
            bool isAdmin = false;
            if (Session["login"] != null)
            {
                var tv = Session["login"] as WebBanDoTheThao.Models.thanhvien;
                currentUser = tv != null ? tv.TenDangNhap : null;
                otherUser = "admin";
            }
            else if (Session["user"] != null)
            {
                currentUser = Session["user"].ToString();
                otherUser = "admin";
            }
            else if (Session["admin"] != null)
            {
                currentUser = "admin";
                otherUser = Request.QueryString["user"] ?? "";
                isAdmin = true;
                if (string.IsNullOrEmpty(otherUser))
                    return Content("Admin: Hãy chọn user để chat! Thêm ?user=TenDangNhap vào URL.");
            }
            else
            {
                return Content("Không xác định người chat!");
            }

            var messages = db.ChatMessages
                .Where(m => (m.Sender == currentUser && m.Receiver == otherUser) || (m.Sender == otherUser && m.Receiver == currentUser))
                .OrderBy(m => m.SentAt)
                .ToList();

            if (isAdmin && !string.IsNullOrWhiteSpace(otherUser))
            {
                var unreadMessages = db.ChatMessages
                    .Where(m => m.Sender == otherUser && m.Receiver == "admin" && !m.IsRead)
                    .ToList();

                if (unreadMessages.Any())
                {
                    foreach (var message in unreadMessages)
                    {
                        message.IsRead = true;
                    }
                    db.SaveChanges();
                }
            }

            ViewBag.OtherUser = otherUser;
            ViewBag.OrderId = orderId;
            if (isAdmin)
                return View("AdminChat", messages);
            return View(messages);
        }

        [HttpPost]
        public ActionResult Send(string content, string receiver, int? orderId)
        {
            if (Session["login"] == null && Session["user"] == null && Session["admin"] == null)
                return RedirectToAction("Login", "Home");

            string sender;
            string redirectUser;
            if (Session["login"] != null)
            {
                var tv = Session["login"] as WebBanDoTheThao.Models.thanhvien;
                sender = tv != null ? tv.TenDangNhap : null;
                receiver = "admin";
                redirectUser = "admin";
            }
            else if (Session["user"] != null)
            {
                sender = Session["user"].ToString();
                receiver = "admin";
                redirectUser = "admin";
            }
            else if (Session["admin"] != null)
            {
                sender = "admin";
                // receiver lấy từ form (ẩn), hoặc query
                redirectUser = receiver;
            }
            else
            {
                return RedirectToAction("Login", "Home");
            }

            if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(receiver))
                return RedirectToAction("Index", new { user = redirectUser, orderId = orderId });

            ChatMessage msg = new ChatMessage
            {
                Sender = sender,
                Receiver = receiver,
                Content = content,
                SentAt = DateTime.Now,
                IsRead = false
            };
            db.ChatMessages.Add(msg);
            db.SaveChanges();
            return RedirectToAction("Index", new { user = redirectUser, orderId = orderId });
        }
    }
} 