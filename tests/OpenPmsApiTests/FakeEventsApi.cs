// API-EVENTS: the event stream (GET /events) of the fake API. Each connection is recorded (its Types and Last-Event-ID); a test writes events,
// keepalives and resets to the open connection, closes it or drops it, or has the next ones refused. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeEventsApi {
		private readonly object _lock=new object();
		private readonly List<FakeEventConnection> _listConnections=new List<FakeEventConnection>();
		private readonly SemaphoreSlim _semaphoreSlimConnected=new SemaphoreSlim(0);

		///<summary>When set, a new stream is refused with this status (403, 503) as problem details.</summary>
		public int RefuseStatus { get; set; }

		///<summary>READS-G10: on the answer of every stream.</summary>
		public Dictionary<string,string> DictHeadersAnswer { get; }=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

		public sealed class FakeEventConnection {
			public string Types="";
			public string LastEventId="";
			///<summary>API-READS: the request's Position and Series ("" when not sent).</summary>
			public string Position="";
			public string Series="";
			///<summary>The request's Openpms-Background header ("" when not sent).</summary>
			public string Background="";
			internal readonly Channel<string?> Channel=System.Threading.Channels.Channel.CreateUnbounded<string?>();
			internal bool IsDrop;
			///<summary>Set when the client closed the connection.</summary>
			public volatile bool IsClosedByClient;
		}

		public List<FakeEventConnection> GetConnections() {
			lock(_lock) {
				return _listConnections.ToList();
			}
		}

		///<summary>Waits until connection number count (1 the first) is open; false after the time-out.</summary>
		public bool WaitForConnection(int count,TimeSpan timeout) {
			DateTime dateTimeEnd=DateTime.UtcNow+timeout;
			while(true) {
				lock(_lock) {
					if(_listConnections.Count>=count) {
						return true;
					}
				}
				TimeSpan timeSpanLeft=dateTimeEnd-DateTime.UtcNow;
				if(timeSpanLeft<=TimeSpan.Zero || !_semaphoreSlimConnected.Wait(timeSpanLeft)) {
					lock(_lock) {
						return _listConnections.Count>=count;
					}
				}
			}
		}

		private FakeEventConnection GetLast() {
			lock(_lock) {
				return _listConnections.Last();
			}
		}

		///<summary>Writes one event (a SystemEvent) to the open connection.</summary>
		public void Send(long eventNum,string type,string resource="",long? key=null,string[]? days=null) {
			Dictionary<string,object?> dict=new Dictionary<string,object?> {
				["EventNum"]=eventNum,
				["Type"]=type,
				["Resource"]=resource,
				["Key"]=key,
				["ServerDateTime"]=new DateTimeOffset(2026,12,10,9,0,0,TimeSpan.Zero),
			};
			if(days!=null) {
				dict["Days"]=days;
			}
			string data=JsonSerializer.Serialize(dict);
			SendRaw("id: "+eventNum.ToString(CultureInfo.InvariantCulture)+"\nevent: "+type+"\ndata: "+data+"\n\n");
		}

		///<summary>API-READS: "up to N".</summary>
		public void SendPosition(string series,long eventNum) {
			SendRaw("id: "+eventNum.ToString(CultureInfo.InvariantCulture)+"\nevent: position\ndata: "+JsonSerializer.Serialize(new Dictionary<string,object> {
				["Series"]=series,["EventNum"]=eventNum,["ServerDateTime"]=DateTimeOffset.UtcNow })+"\n\n");
		}

		public void SendKeepalive() {
			SendRaw(": keepalive\n\n");
		}

		public void SendReset() {
			SendRaw("event: reset\ndata: {}\n\n");
		}

		///<summary>Writes text as it is (a malformed event, CRLF line ends).</summary>
		public void SendRaw(string text) {
			GetLast().Channel.Writer.TryWrite(text);
		}

		///<summary>Ends the open connection as the API closes it (the answer completes).</summary>
		public void Close() {
			GetLast().Channel.Writer.TryWrite(null);
		}

		///<summary>Ends every open connection (the server stops).</summary>
		public void EndAll() {
			foreach(FakeEventConnection fakeEventConnection in GetConnections()) {
				fakeEventConnection.Channel.Writer.TryWrite(null);
			}
		}

		///<summary>Drops the open connection (aborted, no proper end).</summary>
		public void Drop() {
			FakeEventConnection fakeEventConnection=GetLast();
			fakeEventConnection.IsDrop=true;
			fakeEventConnection.Channel.Writer.TryWrite(null);
		}

		internal async Task StreamAsync(HttpContext httpContext,RecordedRequest recordedRequest) {
			if(RefuseStatus!=0) {
				(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answer=FakeApiServer.Problem(RefuseStatus,
					RefuseStatus==403 ? "forbidden" : "unavailable",RefuseStatus==403 ? "Not permitted." : "The events are not available now.");
				httpContext.Response.StatusCode=answer.status;
				httpContext.Response.ContentType=answer.contentType;
				await httpContext.Response.WriteAsync(answer.body);
				return;
			}
			FakeEventConnection fakeEventConnection=new FakeEventConnection();
			fakeEventConnection.Types=httpContext.Request.Query["Types"].ToString();
			fakeEventConnection.Position=httpContext.Request.Query["Position"].ToString();
			fakeEventConnection.Series=httpContext.Request.Query["Series"].ToString();
			fakeEventConnection.LastEventId=recordedRequest.GetHeader("Last-Event-ID");
			fakeEventConnection.Background=recordedRequest.GetHeader("Openpms-Background");
			httpContext.Response.StatusCode=200;
			httpContext.Response.ContentType="text/event-stream";
			httpContext.Response.Headers["Cache-Control"]="no-store";
			foreach(KeyValuePair<string,string> keyValuePair in DictHeadersAnswer) {
				httpContext.Response.Headers[keyValuePair.Key]=keyValuePair.Value;
			}
			await httpContext.Response.Body.FlushAsync();
			lock(_lock) {
				_listConnections.Add(fakeEventConnection);
			}
			_semaphoreSlimConnected.Release();
			try {
				while(true) {
					string? text=await fakeEventConnection.Channel.Reader.ReadAsync(httpContext.RequestAborted);
					if(text==null) {
						if(fakeEventConnection.IsDrop) {
							httpContext.Abort();
						}
						return;
					}
					byte[] arrayBytes=Encoding.UTF8.GetBytes(text);
					await httpContext.Response.Body.WriteAsync(arrayBytes,0,arrayBytes.Length,httpContext.RequestAborted);
					await httpContext.Response.Body.FlushAsync(httpContext.RequestAborted);
				}
			}
			catch(OperationCanceledException) {
				fakeEventConnection.IsClosedByClient=true;//the client closed the stream
			}
		}
	}
}
