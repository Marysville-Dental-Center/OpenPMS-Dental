// SPEED step 1 (docs/specs/speed.md, section 2): the pool of connections that are not reset before each use, for commands that leave nothing behind
// (SessionSql.IsPlain). What the reset did besides is done here: a connection that was idle is asked whether it is still alive.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using MySqlConnector;

namespace DataConnectionBase {
	internal static class PlainConnections {
		///<summary>A connection used again within this time is not asked whether it is alive: questions that follow each other cost one trip.</summary>
		public static readonly TimeSpan IdleBeforePing=TimeSpan.FromSeconds(1);
		///<summary>Seconds. A server's setting that another computer changed (SET GLOBAL) reaches a plain connection at the latest after this time.</summary>
		public const uint LIFETIME_SECONDS=300;
		private const int MAX_NOTED=256;
		///<summary>When each pooled connection was last taken (Environment.TickCount64), by its pool (the driver's string) and the server's number for it. The driver
		///gives connections of its own accord and does not say how long one was idle, so this is the process's own record of its pools.</summary>
		private static readonly Dictionary<(string,int),long> _dictTicksTaken=new Dictionary<(string,int),long>();

		///<summary>The driver string of the pool without the reset.</summary>
		public static string GetDriverString(string driverString) {
			MySqlConnectionStringBuilder builder=new MySqlConnectionStringBuilder(driverString);
			builder.ConnectionReset=false;
			builder.ConnectionLifeTime=LIFETIME_SECONDS;
			return builder.ConnectionString;
		}

		///<summary>Opens the connection. One that waited in the pool for IdleBeforePing or longer is asked first (one trip); when it is dead, all that waited with it are
		///given up, and a new one is opened. Throws the driver's exceptions, as Open does.</summary>
		public static void Open(MySqlConnection mySqlConnection,string pool) {
			mySqlConnection.Open();
			if(WasIdle(pool,mySqlConnection.ServerThread) && !mySqlConnection.Ping()) {
				MySqlConnection.ClearPool(mySqlConnection);
				mySqlConnection.Close();
				mySqlConnection.Open();
				WasIdle(pool,mySqlConnection.ServerThread);//noted as taken
			}
		}

		///<summary>Whether the connection was taken before and not within IdleBeforePing; notes that it is taken now.</summary>
		private static bool WasIdle(string pool,int serverThread) {
			long ticksNow=Environment.TickCount64;
			lock(_dictTicksTaken) {
				bool isKnown=_dictTicksTaken.TryGetValue((pool,serverThread),out long ticksTaken);
				if(!isKnown && _dictTicksTaken.Count>=MAX_NOTED) {
					//The driver closes what is idle for 3 minutes; twice its life time is far longer.
					foreach((string,int) key in _dictTicksTaken.Where(x => ticksNow-x.Value>LIFETIME_SECONDS*2000).Select(x => x.Key).ToList()) {
						_dictTicksTaken.Remove(key);
					}
				}
				_dictTicksTaken[(pool,serverThread)]=ticksNow;
				return isKnown && ticksNow-ticksTaken>=IdleBeforePing.TotalMilliseconds;
			}
		}
	}
}
