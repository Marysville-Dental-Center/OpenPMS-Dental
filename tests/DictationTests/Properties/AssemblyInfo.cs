// Tests of dictation's hardware layer (SCRIBE-1b, docs/port-notes/SCRIBE-1b.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;

//No database and no shared file: each test has its own temporary folder, its own recorder and its own thread.
[assembly: Parallelize(Scope=ExecutionScope.ClassLevel)]
