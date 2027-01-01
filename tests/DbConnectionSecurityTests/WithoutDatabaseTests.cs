// The program without a database (WithoutDatabase): a question that no server can answer is refused at once, and one that names its server is sent as before. No server is needed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;

namespace DbConnectionSecurityTests {
	[TestClass]
	[DoNotParallelize]//the refusal is the process's
	public class WithoutDatabaseTests {
		private const string SERVER_NONE="127.0.0.1:1";
		private const string SQL="SELECT ValueString FROM preference WHERE ValueString='Example'";
		private readonly List<string> _listLines=new List<string>();
		///<summary>What another test left as the process's connection: put away for these tests.</summary>
		private readonly Dictionary<FieldInfo,object?> _dictConnection=new Dictionary<FieldInfo,object?>();

		[TestInitialize]
		public void TestInitialize() {
			foreach(string name in new[] { "_serverName","_connectionString" }) {
				FieldInfo fieldInfo=typeof(DataConnection).GetField(name,BindingFlags.Static|BindingFlags.NonPublic)!;
				_dictConnection[fieldInfo]=fieldInfo.GetValue(null);
				fieldInfo.SetValue(null,"");
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			WithoutDatabase.Install(null,null);
			DataConnection.ConnectionRetryTimeoutSeconds=0;
			DataConnection.DoThrowOnAutoRetryTimeout=false;
			DataConnectionEvent.Fired-=NoteWait;
			foreach(KeyValuePair<FieldInfo,object?> keyValuePair in _dictConnection) {
				keyValuePair.Key.SetValue(null,keyValuePair.Value);
			}
		}

		///<summary>A thread that tries the connection again and again begins with this.</summary>
		private void NoteWait(DataConnectionEventArgs e) {
			_listLines.Add("A wait for the database began.");
		}

		///<summary>On a thread of its own, which has no connection of its own either.</summary>
		private static void RunWithoutConnection(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					Assert.IsFalse(DataConnection.HasDatabaseConnection);
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.Start();
			thread.Join();
			if(exception!=null) {
				throw new AssertFailedException(exception.ToString(),exception);
			}
		}

		[TestMethod]
		public void EveryWayToAsk_IsRefusedAtOnce_AndTheLogHasTheCallerOnce() {
			WithoutDatabase.Install(() => true,x => _listLines.Add(x));
			DataConnectionEvent.Fired+=NoteWait;
			RunWithoutConnection(() => {
				DataConnection.ConnectionRetryTimeoutSeconds=60;//as the program's main window sets both
				DataConnection.DoThrowOnAutoRetryTimeout=true;
				Assert.ThrowsExactly<NoDatabaseException>(() => new DataConnection().GetTable(SQL),"The first loads the driver.");
				Stopwatch stopwatch=Stopwatch.StartNew();
				foreach((string name,Action action) in new (string,Action)[] {
					("GetTable",() => new DataConnection().GetTable(SQL)),
					("GetScalar",() => new DataConnection().GetScalar(SQL)),
					("NonQ",() => new DataConnection().NonQ("UPDATE preference SET ValueString='Example'")),
					("the connection with fewer permissions",() => new DataConnection(true).GetTable(SQL)),
					("another database of the same server",() => new DataConnection("example").GetTable(SQL)),
					("the driver",() => DataConnection.GetCurrentConnectionString()),
					("the driver with fewer permissions",() => DataConnection.GetLowConnectionString()),
				}) {
					NoDatabaseException noDatabaseException=Assert.ThrowsExactly<NoDatabaseException>(action,name);
					Assert.AreEqual(nameof(WithoutDatabaseTests)+"."+nameof(EveryWayToAsk_IsRefusedAtOnce_AndTheLogHasTheCallerOnce),noDatabaseException.Caller,name);
					Assert.IsFalse(noDatabaseException.Message.Contains("ValueString"),"Never the SQL text: "+noDatabaseException.Message);
				}
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(1),"Seven questions took "+stopwatch.Elapsed);
			});
			Assert.AreEqual(1,_listLines.Count,string.Join("\r\n",_listLines));
			StringAssert.Contains(_listLines.Single(),nameof(EveryWayToAsk_IsRefusedAtOnce_AndTheLogHasTheCallerOnce));
			Assert.IsFalse(_listLines.Single().Contains("ValueString"),_listLines.Single());
		}

		///<summary>The setup's test of a server, an office server's list of databases, a backup's target.</summary>
		[TestMethod]
		public void AConnectionThatNamesItsServer_IsTriedAsBefore() {
			WithoutDatabase.Install(() => true,x => _listLines.Add(x));
			RunWithoutConnection(() => {
				using DataConnection dataConnection=new DataConnection(SERVER_NONE,"","root","",DatabaseType.MySql,DevDbTls.GetSslCa(SERVER_NONE));
				Assert.ThrowsExactly<MySqlException>(() => dataConnection.GetTable(SQL,false));
				using DataConnection dataConnectionSetDb=new DataConnection();
				Assert.ThrowsExactly<MySqlException>(() => dataConnectionSetDb.SetDb(SERVER_NONE,"example","root","","","",DatabaseType.MySql,DevDbTls.GetSslCa(SERVER_NONE)));
			});
			Assert.AreEqual(0,_listLines.Count);
		}

		///<summary>The tools and the server's programs never install it, and the program with a database says no.</summary>
		[TestMethod]
		public void WhereNobodyRunsWithoutADatabase_NothingIsRefused() {
			WithoutDatabase.Install(() => false,x => _listLines.Add(x));
			RunWithoutConnection(() => Assert.IsNotNull(DataConnection.GetCurrentConnectionString()));
			WithoutDatabase.Install(null,null);
			RunWithoutConnection(() => Assert.IsNotNull(DataConnection.GetCurrentConnectionString()));
			Assert.AreEqual(0,_listLines.Count);
		}
	}
}
