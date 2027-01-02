// MOVE-PRACTICE: the updater service asks the connection settings tool to forget the old connection only where one is kept, and goes on when that fails.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class OldConnectionTimerTests {
		[TestMethod]
		public void TheToolIsAsked_OnlyWhereSomethingIsKept() {
			string folder=Path.Combine(Path.GetTempPath(),"opms_old_connection_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				List<string> listRuns=new List<string>();
				List<string> listLog=new List<string>();
				OldConnectionTimer oldConnectionTimer=new OldConnectionTimer(folder,listLog.Add,(pathTool,arguments) => {
					listRuns.Add(Path.GetRelativePath(folder,pathTool)+" "+arguments);
					return listRuns.Count==1 ? 0 : throw new IOException("made up");
				});
				File.WriteAllText(Path.Combine(folder,"OpenPmsDentalDbSettings.exe"),"made up");
				oldConnectionTimer.Look();
				Assert.AreEqual(0,listRuns.Count+listLog.Count);
				Directory.CreateDirectory(Path.Combine(folder,"ConnectionSettings","BeforeTheServer"));
				oldConnectionTimer.Look();
				CollectionAssert.AreEqual(new[] { "OpenPmsDentalDbSettings.exe /silent /forgetold" },listRuns);
				CollectionAssert.AreEqual(new[] { "old connection: looked whether it has to go; exit code 0" },listLog);
				oldConnectionTimer.Look();
				Assert.AreEqual("old connection: IOException; tried again tomorrow",listLog[1]);
				File.Delete(Path.Combine(folder,"OpenPmsDentalDbSettings.exe"));
				oldConnectionTimer.Look();
				Assert.AreEqual(2,listRuns.Count,"No tool: an installation that is being changed.");
			}
			finally {
				Directory.Delete(folder,true);
			}
		}
	}
}
