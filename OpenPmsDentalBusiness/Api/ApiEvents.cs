// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the OpenPMS API's event stream (GET /events, Server-Sent Events) as the program
// reads it. An event names what changed, never the record: each subscriber reads that with its own call. The stream's text is untrusted input:
// a line over 64 KiB, an id that is not a number or a data that is not a SystemEvent ends the stream as a whole, and the log gets the event's type
// and number only. The connection reads line by line with a read timeout (three keepalives missed: the connection is dead).
// API-READS, piece G4 (docs/specs/api-reads.md, section 4.3): an API with the feature Position also says "up to N" every 5 seconds (ApiEventPosition).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One event of the stream (the specification's SystemEvent): what changed, never the record itself.</summary>
	public sealed class ApiEvent {
		public long EventNum { get; set; }
		public string Type { get; set; }="";
		public string Resource { get; set; }="";
		public long? Key { get; set; }
		public long? PatNum { get; set; }
		public long? ClinicNum { get; set; }
		public DateTimeOffset ServerDateTime { get; set; }
		///<summary>Only with system.changes_unknown: the types, or families of them, that it may concern. Null: every type.</summary>
		public IReadOnlyList<string>? Types { get; set; }
		///<summary>With an event of an appointment or a schedule block: the days concerned, the old and the new one. Null: not known, so any day.</summary>
		public IReadOnlyList<DateTime>? Days { get; set; }
		///<summary>With an event of a task or a task list: the lists concerned, the old and the new one, each with those above it, 0 for the main trunk. Null: not known, so any list.</summary>
		public IReadOnlyList<long>? TaskListNums { get; set; }
		///<summary>With task.unread.updated: whose mark changed. Null: anybody's.</summary>
		public long? UserNum { get; set; }
		///<summary>With an event of an e-mail message: the mailboxes concerned, of those that this user may see. Empty: none of theirs. Null: not known, so any mailbox.</summary>
		public IReadOnlyList<long>? EmailAddressNums { get; set; }
	}

	///<summary>"Up to N" (the specification's SystemPosition, the line "event: position"): every event up to EventNum that this user may see was sent on this stream before it.</summary>
	public sealed class ApiEventPosition {
		public string Series { get; }
		public long EventNum { get; }
		public DateTimeOffset ServerDateTime { get; }

		public ApiEventPosition(string series,long eventNum,DateTimeOffset serverDateTime) {
			Series=series;
			EventNum=eventNum;
			ServerDateTime=serverDateTime;
		}
	}

	///<summary>The stream refused as a whole (a bound passed, a malformed event) or gone quiet past the read timeout; the stream reconnects.</summary>
	public sealed class ApiEventStreamException:Exception {
		public ApiEventStreamException(string message):base(message) {
		}
	}

	///<summary>Reads the stream's lines into events, as the Server-Sent Events format has them: "field: value" lines, a blank line ends a message;
	///comment lines (": keepalive") are skipped; several data lines are joined with a line feed. A message is an event (id, event, data), or
	///"event: reset" (events were lost: every subscriber reads again what it shows), or "event: position" (ApiEventPosition). A message with another name
	///without a point is none of the events, whose types have one: it is passed over.</summary>
	public sealed class ApiEventParser {
		public const int MaxLineChars=64*1024;
		public const int MaxTypeChars=100;
		///<summary>More names of types or more days in one event than this: taken as not known.</summary>
		private const int MaxItems=400;
		public const string TypeReset="reset";
		public const string TypePosition="position";
		private static readonly Regex _regexType=new Regex(@"^[a-z0-9_]+(\.[a-z0-9_]+)*$",RegexOptions.CultureInvariant);
		private string _id="";
		private string _event="";
		private readonly StringBuilder _stringBuilderData=new StringBuilder();
		private bool _hasData;

		///<summary>For a stream without "up to N": such a line is passed over.</summary>
		public ApiEvent? ReadLine(string line,out bool isReset) {
			return ReadLine(line,out isReset,out _);
		}

		///<summary>Takes one line (without its line end). Returns the event a blank line completes, or null (more lines needed, a comment, an empty
		///message); isReset is true for "event: reset", apiEventPosition is set for "event: position". Throws ApiEventStreamException for a line or message the program refuses.</summary>
		public ApiEvent? ReadLine(string line,out bool isReset,out ApiEventPosition? apiEventPosition) {
			isReset=false;
			apiEventPosition=null;
			if(line.Length>MaxLineChars) {
				throw new ApiEventStreamException("A line of the OpenPMS API's event stream is longer than "+MaxLineChars+" characters.");
			}
			if(line=="") {
				return EndMessage(out isReset,out apiEventPosition);
			}
			if(line[0]==':') {
				return null;//a comment: the keepalive
			}
			int indexColon=line.IndexOf(':');
			string field=indexColon<0 ? line : line.Substring(0,indexColon);
			string value=indexColon<0 ? "" : line.Substring(indexColon+1);
			if(value.StartsWith(" ",StringComparison.Ordinal)) {
				value=value.Substring(1);
			}
			switch(field) {
				case "id":
					_id=value;
					break;
				case "event":
					_event=value;
					break;
				case "data":
					if(_hasData) {
						_stringBuilderData.Append('\n');
					}
					if(_stringBuilderData.Length+value.Length>MaxLineChars) {
						throw new ApiEventStreamException("An event of the OpenPMS API's event stream is longer than "+MaxLineChars+" characters.");
					}
					_stringBuilderData.Append(value);
					_hasData=true;
					break;
				default:
					break;//retry and any other field: not used
			}
			return null;
		}

		private ApiEvent? EndMessage(out bool isReset,out ApiEventPosition? apiEventPosition) {
			isReset=false;
			apiEventPosition=null;
			string id=_id;
			string type=_event;
			string data=_stringBuilderData.ToString();
			bool hasData=_hasData;
			_id="";
			_event="";
			_stringBuilderData.Clear();
			_hasData=false;
			if(type==TypeReset) {
				isReset=true;
				return null;
			}
			if(!hasData && type=="" && id=="") {
				return null;
			}
			if(type!="" && type!=TypePosition && _regexType.IsMatch(type) && !type.Contains('.')) {
				return null;//something newer than this program
			}
			string typeShown=type.Length<=MaxTypeChars && _regexType.IsMatch(type) ? type : "(not a type)";
			if(!long.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out long eventNum) || (eventNum<=0 && type!=TypePosition)) {
				throw new ApiEventStreamException("An event of the OpenPMS API's event stream ("+typeShown+") has an id that is not a number.");
			}
			ApiEvent? apiEvent=null;
			try {
				if(type==TypePosition) {
					apiEventPosition=ParsePosition(data);
				}
				else {
					apiEvent=Parse(data);
				}
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException || ex is KeyNotFoundException) {
				throw new ApiEventStreamException("Event "+eventNum.ToString(CultureInfo.InvariantCulture)+" ("+typeShown+") of the OpenPMS API's event stream "
					+"is not a SystemEvent.");
			}
			if((apiEvent?.EventNum??apiEventPosition?.EventNum)!=eventNum || (apiEvent!=null && type!="" && apiEvent.Type!=type)) {
				throw new ApiEventStreamException("Event "+eventNum.ToString(CultureInfo.InvariantCulture)+" ("+typeShown+") of the OpenPMS API's event stream "
					+"does not match its id or type.");
			}
			return apiEvent;
		}

		private static ApiEventPosition ParsePosition(string data) {
			using JsonDocument jsonDocument=JsonDocument.Parse(data,new JsonDocumentOptions { MaxDepth=4 });
			JsonElement jsonElement=jsonDocument.RootElement;
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				throw new FormatException("Not an object.");
			}
			string series=jsonElement.GetProperty("Series").GetString()??"";
			if(series=="" || series.Length>ApiAsOf.MaxSeriesChars || !series.All(char.IsAsciiLetterOrDigit)) {
				throw new FormatException("Not a series.");
			}
			return new ApiEventPosition(series,jsonElement.GetProperty("EventNum").GetInt64(),jsonElement.GetProperty("ServerDateTime").GetDateTimeOffset());
		}

		///<summary>The SystemEvent: EventNum, Type and ServerDateTime required; Resource, Key, PatNum, ClinicNum, Types, Days, TaskListNums, UserNum and EmailAddressNums optional. Throws for
		///anything else.</summary>
		private static ApiEvent Parse(string data) {
			using JsonDocument jsonDocument=JsonDocument.Parse(data,new JsonDocumentOptions { MaxDepth=4 });
			JsonElement jsonElement=jsonDocument.RootElement;
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				throw new FormatException("Not an object.");
			}
			ApiEvent apiEvent=new ApiEvent();
			apiEvent.EventNum=jsonElement.GetProperty("EventNum").GetInt64();
			apiEvent.Type=jsonElement.GetProperty("Type").GetString()??"";
			if(apiEvent.Type.Length>MaxTypeChars || !_regexType.IsMatch(apiEvent.Type)) {
				throw new FormatException("Not a type.");
			}
			apiEvent.ServerDateTime=jsonElement.GetProperty("ServerDateTime").GetDateTimeOffset();
			if(jsonElement.TryGetProperty("Resource",out JsonElement jsonResource) && jsonResource.ValueKind==JsonValueKind.String) {
				string resource=jsonResource.GetString()??"";
				apiEvent.Resource=resource.Length<=500 ? resource : "";
			}
			apiEvent.Key=GetLong(jsonElement,"Key");
			apiEvent.PatNum=GetLong(jsonElement,"PatNum");
			apiEvent.ClinicNum=GetLong(jsonElement,"ClinicNum");
			List<string>? listTypes=GetTexts(jsonElement,"Types");
			apiEvent.Types=listTypes!=null && listTypes.Count>0 && listTypes.All(IsPattern) ? listTypes : null;
			List<DateTime> listDays=new List<DateTime>();
			List<string>? listDaysText=GetTexts(jsonElement,"Days");
			foreach(string day in listDaysText??new List<string>()) {
				if(DateTime.TryParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date)) {
					listDays.Add(date);
				}
			}
			apiEvent.Days=listDays.Count>0 && listDays.Count==listDaysText!.Count ? listDays : null;
			apiEvent.TaskListNums=GetNumbers(jsonElement,"TaskListNums");
			apiEvent.UserNum=GetLong(jsonElement,"UserNum");
			apiEvent.EmailAddressNums=GetNumbers(jsonElement,"EmailAddressNums",isEmptyNone:true);
			return apiEvent;
		}

		///<summary>Null for what is left out, and for what is no list of texts or too long a one: all of it counts then as not known, never a part.</summary>
		private static List<string>? GetTexts(JsonElement jsonElement,string name) {
			if(!jsonElement.TryGetProperty(name,out JsonElement jsonValue) || jsonValue.ValueKind!=JsonValueKind.Array || jsonValue.GetArrayLength()>MaxItems) {
				return null;
			}
			List<string> listTexts=new List<string>();
			foreach(JsonElement jsonItem in jsonValue.EnumerateArray()) {
				if(jsonItem.ValueKind!=JsonValueKind.String) {
					return null;
				}
				listTexts.Add(jsonItem.GetString()??"");
			}
			return listTexts;
		}

		///<summary>As GetTexts: whole, or null for not known. An empty list says nothing either, unless the specification says that it is none (isEmptyNone).</summary>
		private static List<long>? GetNumbers(JsonElement jsonElement,string name,bool isEmptyNone=false) {
			if(!jsonElement.TryGetProperty(name,out JsonElement jsonValue) || jsonValue.ValueKind!=JsonValueKind.Array || (jsonValue.GetArrayLength()==0 && !isEmptyNone) || jsonValue.GetArrayLength()>MaxItems) {
				return null;
			}
			List<long> listNumbers=new List<long>();
			foreach(JsonElement jsonItem in jsonValue.EnumerateArray()) {
				if(jsonItem.ValueKind!=JsonValueKind.Number || !jsonItem.TryGetInt64(out long number)) {
					return null;
				}
				listNumbers.Add(number);
			}
			return listNumbers;
		}

		private static long? GetLong(JsonElement jsonElement,string name) {
			if(!jsonElement.TryGetProperty(name,out JsonElement jsonValue) || jsonValue.ValueKind==JsonValueKind.Null) {
				return null;
			}
			return jsonValue.GetInt64();
		}

		///<summary>Whether a type pattern is one the stream can ask for: a type, or a family ending in ".*".</summary>
		public static bool IsPattern(string pattern) {
			string type=pattern.EndsWith(".*",StringComparison.Ordinal) ? pattern.Substring(0,pattern.Length-2) : pattern;
			return type.Length>0 && type.Length<=MaxTypeChars && _regexType.IsMatch(type);
		}

		///<summary>Whether type matches pattern: the type itself, or a family (clearinghouse.* matches clearinghouse.delivery.updated).</summary>
		public static bool IsMatch(string pattern,string type) {
			if(pattern.EndsWith(".*",StringComparison.Ordinal)) {
				return type.StartsWith(pattern.Substring(0,pattern.Length-1),StringComparison.Ordinal);
			}
			return string.Equals(pattern,type,StringComparison.Ordinal);
		}
	}

	///<summary>One open event stream: its lines, read with a read timeout (on the transport's TimeProvider). Disposing it closes the connection.
	///</summary>
	public sealed class ApiEventConnection:IDisposable {
		private readonly HttpResponseMessage _httpResponseMessage;
		private readonly Stream _stream;
		private readonly TimeSpan _timeSpanRead;
		private readonly TimeProvider _timeProvider;
		private readonly byte[] _arrayBuffer=new byte[8192];
		private int _indexBuffer;
		private int _countBuffer;
		private readonly MemoryStream _memoryStreamLine=new MemoryStream();
		private bool _isEnded;
		///<summary>The last line ended with CR: an LF right after it (perhaps in the next read) belongs to that line end.</summary>
		private bool _isAfterCr;

		public ApiEventConnection(HttpResponseMessage httpResponseMessage,Stream stream,TimeSpan timeSpanRead,TimeProvider timeProvider) {
			_httpResponseMessage=httpResponseMessage;
			_stream=stream;
			_timeSpanRead=timeSpanRead;
			_timeProvider=timeProvider;
		}

		///<summary>The next line without its line end (LF, CRLF or CR), or null when the API closed the stream. Throws ApiEventStreamException when no
		///byte came within the read timeout or a line passes ApiEventParser.MaxLineChars (in UTF-8 bytes, four per character at most);
		///OperationCanceledException when cancellationToken is cancelled; IOException or HttpRequestException when the connection drops.</summary>
		public async Task<string?> ReadLineAsync(CancellationToken cancellationToken) {
			_memoryStreamLine.SetLength(0);
			while(true) {
				if(_indexBuffer>=_countBuffer) {
					if(_isEnded) {
						return _memoryStreamLine.Length>0 ? GetLine() : null;
					}
					_countBuffer=await ReadAsync(cancellationToken).ConfigureAwait(false);
					_indexBuffer=0;
					if(_countBuffer==0) {
						_isEnded=true;
						continue;
					}
				}
				byte b=_arrayBuffer[_indexBuffer++];
				if(_isAfterCr) {
					_isAfterCr=false;
					if(b==(byte)'\n') {
						continue;//CRLF: one line end
					}
				}
				if(b==(byte)'\n') {
					return GetLine();
				}
				if(b==(byte)'\r') {
					_isAfterCr=true;
					return GetLine();
				}
				if(_memoryStreamLine.Length>=ApiEventParser.MaxLineChars*4L) {
					throw new ApiEventStreamException("A line of the OpenPMS API's event stream is longer than "+ApiEventParser.MaxLineChars+" characters.");
				}
				_memoryStreamLine.WriteByte(b);
			}
		}

		private string GetLine() {
			string line=Encoding.UTF8.GetString(_memoryStreamLine.GetBuffer(),0,(int)_memoryStreamLine.Length);
			_memoryStreamLine.SetLength(0);
			return line;
		}

		private async Task<int> ReadAsync(CancellationToken cancellationToken) {
			using CancellationTokenSource cancellationTokenSourceRead=new CancellationTokenSource(_timeSpanRead,_timeProvider);
			using CancellationTokenSource cancellationTokenSourceLinked=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,cancellationTokenSourceRead.Token);
			try {
				return await _stream.ReadAsync(_arrayBuffer.AsMemory(0,_arrayBuffer.Length),cancellationTokenSourceLinked.Token).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested && cancellationTokenSourceRead.IsCancellationRequested) {
				throw new ApiEventStreamException("The OpenPMS API's event stream sent nothing for "+(int)_timeSpanRead.TotalSeconds+" seconds.");
			}
		}

		///<summary>API-RECONNECT (openpms-api-mode.md 3.13): told once when the connection is closed (disposed), so its session counts it as in use
		///until then. Set by ApiSession.</summary>
		internal Action? ActionClosed {
			get { return _actionClosedOnce; }
			set { _actionClosedOnce=value; }
		}
		private Action? _actionClosedOnce;

		public void Dispose() {
			_stream.Dispose();
			_httpResponseMessage.Dispose();
			_memoryStreamLine.Dispose();
			Action? actionClosed=Interlocked.Exchange(ref _actionClosedOnce,null);
			actionClosed?.Invoke();
		}
	}
}
