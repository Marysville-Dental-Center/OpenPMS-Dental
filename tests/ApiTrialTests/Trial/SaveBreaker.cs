// The connection is cut while a save is at work, as when a cable is pulled or the computer sleeps: the program gets no answer, tries once more by itself, or somebody presses Save again. In the end everything
// has to be there once. Only an action that asks for it (Arm), and only on the routed side; what the program says of it is noted beside the result, not said, since the other side has nothing to say.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;

namespace ApiTrialTests {
	public static class SaveBreaker {
		///<summary>The answer is lost, not the save: the connection is cut when the answer is there.</summary>
		public const int AFTER_THE_ANSWER=-1;
		private static readonly object _lock=new object();
		private static string _operationId="";
		private static int _ms;
		private static int _left;
		private static bool _isQuiet;
		private static bool _isAway;
		private static Action? _actionAsItGoesOut;
		private static bool _isEndToNote;

		///<summary>How many requests were cut since Arm.</summary>
		public static int CountCut { get; private set; }

		///<summary>The next requests of this operation, so many (times), are cut so many milliseconds after they went out. Two: the program's own second try, too, so that somebody has to save again.</summary>
		public static void Arm(string operationId,int ms,int times) {
			lock(_lock) {
				_operationId=operationId;
				_ms=ms;
				_left=times;
				_isQuiet=true;
				CountCut=0;
			}
		}

		///<summary>What the program says until End belongs to the cut, though no request of this one's is cut: the service itself goes away.</summary>
		public static void Quiet() {
			lock(_lock) {
				_isQuiet=true;
				CountCut=1;
			}
		}

		///<summary>The next request of this operation waits for the action, and goes out then: what the program asks before its save is answered, and the save itself is met.</summary>
		public static void AsItGoesOut(string operationId,Action action) {
			Quiet();
			lock(_lock) {
				_operationId=operationId;
				_actionAsItGoesOut=action;
			}
		}

		///<summary>Until End no request reaches the service at all.</summary>
		public static void TakeNetworkAway() {
			Quiet();
			lock(_lock) {
				_isAway=true;
			}
		}

		///<summary>What the program says from here on is said again.</summary>
		public static void End() {
			lock(_lock) {
				_operationId="";
				_actionAsItGoesOut=null;
				_left=0;
				_isQuiet=false;
				_isAway=false;
			}
		}

		///<summary>Whether this request is to be cut. It throws what a lost connection throws. A question of the API (409) is no save: it is not cut, and its answer comes back; null: the request has still to be sent.</summary>
		internal static HttpResponseMessage? CutWhenArmed(string operationId,Func<CancellationToken,HttpResponseMessage> funcSend,CancellationToken cancellationToken) {
			int ms;
			Action? actionAsItGoesOut=null;
			lock(_lock) {
				if(operationId==_operationId) {
					actionAsItGoesOut=_actionAsItGoesOut;
					_actionAsItGoesOut=null;
				}
			}
			if(actionAsItGoesOut!=null) {
				actionAsItGoesOut();
				_isEndToNote=true;
			}
			lock(_lock) {
				if(_isAway) {
					throw new HttpRequestException(HttpRequestError.ConnectionError,"The trial has taken the network away.",new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostUnreachable));
				}
				if(_left==0 || operationId!=_operationId) {
					return null;
				}
				_left--;
				ms=_ms;
				CountCut++;
			}
			using CancellationTokenSource cancellationTokenSource=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			if(ms!=AFTER_THE_ANSWER) {
				cancellationTokenSource.CancelAfter(ms);
			}
			string what;
			try {
				HttpResponseMessage httpResponseMessage=funcSend(cancellationTokenSource.Token);
				if((int)httpResponseMessage.StatusCode==409) {
					lock(_lock) {
						_left++;
						CountCut--;
					}
					Note(operationId+": a question, which is not cut");
					return httpResponseMessage;
				}
				httpResponseMessage.Dispose();
				what="answered "+(int)httpResponseMessage.StatusCode+" before the cut";
			}
			catch(Exception ex) when(!cancellationToken.IsCancellationRequested && (ex is OperationCanceledException || ex is HttpRequestException)) {
				what="cut before the answer";
			}
			Note(operationId+", "+(ms==AFTER_THE_ANSWER ? "the answer lost" : "cut after "+ms.ToString(CultureInfo.InvariantCulture)+" ms")+": "+what);
			throw new HttpRequestException(HttpRequestError.ResponseEnded,"The trial cut the connection.",new IOException("The trial cut the connection."));
		}

		///<summary>How the request ended that AsItGoesOut has met: ConnectionError, the service was gone before it; ResponseEnded, the service went away while it was at work on it. Always false, for a filter.</summary>
		internal static bool NoteEnd(Exception? exception) {
			if(_isEndToNote) {
				_isEndToNote=false;
				Note("the save's request: "+(exception==null ? "answered" : exception is HttpRequestException httpRequestException ? httpRequestException.HttpRequestError.ToString() : exception.GetType().Name));
			}
			return false;
		}

		///<summary>True: a message of the program that belongs to the cut.</summary>
		internal static bool TakeMessage(string said) {
			lock(_lock) {
				if(!_isQuiet || CountCut==0) {
					return false;
				}
			}
			Note(said);
			return true;
		}

		///<summary>broken-(process).txt, beside the result.</summary>
		public static void Note(string what) {
			lock(_lock) {
				File.AppendAllText(Path.Combine(TrialResult.GetFolder(),"broken-"+Environment.ProcessId.ToString(CultureInfo.InvariantCulture)+".txt"),DateTime.Now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+" "
					+what.Replace("\r"," ").Replace("\n"," ")+"\r\n");
			}
		}
	}
}
