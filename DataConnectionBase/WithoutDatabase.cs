// The program without a database: a question that is sent to the database all the same is refused at once, before a connection is tried. Without this the driver looked for a server on this computer, six
// seconds each time, and DataConnection took it for a lost connection and tried again for a minute, while the window stood still.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Concurrent;
using System.Data.Common;

namespace DataConnectionBase {
	///<summary>A question for the database on a computer that has none. Its message names the method that asked, never the SQL text, which has the values.</summary>
	public class NoDatabaseException:DbException {
		///<summary>The first method above the connection's own classes.</summary>
		public string Caller { get; }

		public NoDatabaseException(string caller):base("This computer has no database connection, and the database was asked by "+caller+".") {
			Caller=caller;
		}
	}

	///<summary>Off until the program says at its start when it runs without a database, so the tools and the server's programs are as before. A connection that names its server (the setup's, an office
	///server's lists, a backup's) is never refused.</summary>
	public static class WithoutDatabase {
		///<summary>A caller is written to the log again after this time: a timer that asks would fill it.</summary>
		private static readonly TimeSpan _logInterval=TimeSpan.FromMinutes(1);
		private static readonly ConcurrentDictionary<string,long> _dictTicksLogged=new ConcurrentDictionary<string,long>(StringComparer.Ordinal);
		private static Func<bool> _funcIsOn;
		private static Action<string> _actionLog;

		///<summary>funcIsOn: whether the program runs without a database; asked at each question that has no server. actionLog: gets a line with the caller's name.</summary>
		public static void Install(Func<bool> funcIsOn,Action<string> actionLog) {
			_funcIsOn=funcIsOn;
			_actionLog=actionLog;
			_dictTicksLogged.Clear();
		}

		///<summary>For a question without a server's name: refuses it, or lets it go on as before.</summary>
		internal static void Check() {
			if(_funcIsOn==null || !_funcIsOn()) {
				return;
			}
			string caller=DatabaseGuard.GetCaller();
			long ticksNow=Environment.TickCount64;
			if(!_dictTicksLogged.TryGetValue(caller,out long ticksLogged) || ticksNow-ticksLogged>=_logInterval.TotalMilliseconds) {
				_dictTicksLogged[caller]=ticksNow;
				_actionLog?.Invoke("NO-DATABASE: the database was asked by "+caller+", and this computer has no connection to one: refused.");
			}
			throw new NoDatabaseException(caller);
		}
	}
}
