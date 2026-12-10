using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Maximus.Reporting.Desktop.Security
{
    public sealed class WinCcUserContext
    {
        public bool ESignatureEnabled { get; set; }

        public int CurrentUserGroupId { get; set; }

        public int CheckedByGroupId { get; set; }

        public int ApprovedByGroupId { get; set; }
    }
}
