// Tests of the softphone (CRM-3a, docs/specs/crm.md section 4.1.7).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;

//The live tests open UDP, TCP and TLS ports on 127.0.0.1 and load copies of opms_sip.dll; the settings tests write temporary files.
[assembly: DoNotParallelize]
