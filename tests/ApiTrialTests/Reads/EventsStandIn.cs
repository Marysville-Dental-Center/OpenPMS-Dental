// READS-G10: the event stream of what stands in for the service (ReadsStandIn): "up to N" several times a second, an event for each change, a reset for a series that is not its own; and each of its faults.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using OpenPmsApi.Tests;

namespace ApiTrialTests.Reads {
	public sealed class EventsStandIn:IDisposable {
		private const string SERIES="s1";
		private readonly object _lock=new object();
		private readonly Timer _timer;
		private int _countConnections;
		private bool _isResetSent;
		private long _num=100;

		public FakeEventsApi Api { get; }=new FakeEventsApi();
		///<summary>The fault that a change is told to nobody.</summary>
		public bool IsSilent { get; set; }
		///<summary>The fault that a reset comes again and again.</summary>
		public bool IsResetRepeated { get; set; }
		public bool IsResetSent {
			get {
				lock(_lock) {
					return _isResetSent;
				}
			}
		}

		public EventsStandIn(string mark) {
			Api.DictHeadersAnswer["openpms-trial"]=mark;
			Api.DictHeadersAnswer["openpms-trial-waiting"]="0";
			_timer=new Timer(x => Tick(),null,TimeSpan.FromMilliseconds(100),TimeSpan.FromMilliseconds(200));
		}

		///<summary>For Openpms-As-Of.</summary>
		public string GetAsOf(long less=0) {
			lock(_lock) {
				return SERIES+"."+(_num-less);
			}
		}

		public void Change(string type,string resource,long key) {
			lock(_lock) {
				_num++;
				if(!IsSilent && _countConnections>0) {
					Api.Send(_num,type,resource,key);
				}
			}
		}

		private void Tick() {
			lock(_lock) {
				List<FakeEventsApi.FakeEventConnection> listConnections=Api.GetConnections();
				if(listConnections.Count==0) {
					return;
				}
				bool isNew=listConnections.Count>_countConnections;
				_countConnections=listConnections.Count;
				string series=listConnections[listConnections.Count-1].Series;
				if(isNew && series!="" && series!=SERIES || _isResetSent && IsResetRepeated) {
					_isResetSent=true;
					Api.SendReset();
				}
				Api.SendPosition(SERIES,_num);
			}
		}

		public void Dispose() {
			_timer.Dispose();
			Api.EndAll();
		}
	}
}
