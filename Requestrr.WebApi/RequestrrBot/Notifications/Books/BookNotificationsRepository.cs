using System;
using System.Collections.Generic;
using System.Linq;

namespace Requestrr.WebApi.RequestrrBot.Notifications.Books
{
    public class BookNotificationsRepository
    {
        private class Notification
        {
            public string UserId { get; }
            public int BookId { get; }
            public Notification(string userId, int bookId)
            {
                UserId = userId;
                BookId = bookId;
            }

            public override bool Equals(object obj)
            {
                return obj is Notification notification &&
                    UserId == notification.UserId &&
                    BookId == notification.BookId;
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(UserId, BookId);
            }
        }


        private HashSet<Notification> _notifications = new HashSet<Notification>();
        private object _lock = new object();

        public BookNotificationsRepository()
        {
            var notifications = NotificationsFile.Read();
            var books = notifications?.Books;

            if (books == null)
            {
                NotificationsFile.WriteBooks(new Dictionary<string, int[]>());
                return;
            }

            foreach (var notification in books)
            {
                foreach (var bookId in notification.BookIds)
                {
                    _notifications.Add(new Notification(notification.UserId.ToString(), (int)bookId));
                }
            }
        }



        public void AddNotification(string userId, int bookId)
        {
            lock (_lock)
            {
                if (_notifications.Add(new Notification(userId, bookId)))
                {
                    NotificationsFile.WriteBooks(_notifications.GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.Select(y => y.BookId).ToArray()));
                }
            }
        }



        public void RemoveNotification(string userId, int bookId)
        {
            lock (_lock)
            {
                if (_notifications.Remove(new Notification(userId, bookId)))
                {
                    NotificationsFile.WriteBooks(_notifications.GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.Select(y => y.BookId).ToArray()));
                }
            }
        }


        public void ChangeBookId(int oldBookId, int newBookId)
        {
            lock (_lock)
            {
                foreach (var notification in _notifications.Where(x => x.BookId == oldBookId).ToArray())
                {
                    _notifications.Remove(notification);
                    _notifications.Add(new Notification(notification.UserId, newBookId));
                }

                NotificationsFile.WriteBooks(_notifications.GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.Select(y => y.BookId).ToArray()));
            }
        }


        public Dictionary<int, HashSet<string>> GetAllBookNotifications()
        {
            lock (_lock)
            {
                return _notifications
                    .GroupBy(x => x.BookId)
                    .ToDictionary(x => x.Key, x => new HashSet<string>(x.Select(y => y.UserId)));
            }
        }


        public bool HasNotification(string userId, int bookId)
        {
            var hasRequest = false;

            lock (_lock)
            {
                hasRequest = _notifications.Contains(new Notification(userId, bookId));
            }

            return hasRequest;
        }
    }
}
