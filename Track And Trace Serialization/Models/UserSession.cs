using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TrackAndTraceSerialization.Models
{
    public static class UserSession
    {
        public static bool IsLogin { get; set; }
        public static string UserName { get; set; }
        public static string Role { get; set; }
    }
}
