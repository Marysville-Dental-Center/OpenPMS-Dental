// READS-G, piece G2 (docs/specs/api-reads.md, sections 4.1, 4.2, 5.2 and 15.1): what an answer of the OpenPMS API says of itself beside its value: how new it is (Openpms-As-Of),
// where its time went (Server-Timing), and the screen a save was asked to answer with (Openpms-Screen). Read by ApiTransport; untrusted, as every answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The screen that a save is asked to answer with: a GET and its parameters, those of its path among them, or a POST that only reads and the members of its body, but never what is personal.
	///The save's operation says which screens it takes (ApiOperation.Screens). Immutable.</summary>
	public sealed class ApiNamedScreen {
		///<summary>In a parameter's value: the key of the record that the save makes, also among others ("12,$Saved"). For a save that makes one only.</summary>
		public const string KEY_SAVED="$Saved";
		///<summary>What the API takes. A longer one is not named, and the program asks for the screen itself.</summary>
		public const int MaxChars=4000;
		public ApiOperation Operation { get; }
		///<summary>What the screen's answer is read as: the operation's answer type, or JsonObject.</summary>
		public Type TypeValue { get; }
		///<summary>The header: "getFamilyModule?PatNum=912".</summary>
		public string Text { get; }
		public bool IsTooLong => Text.Length>MaxChars;

		///<summary>listParameters: by the names of the specification. typeValue: JsonObject, or null for the operation's own type.</summary>
		public ApiNamedScreen(ApiOperation apiOperation,IEnumerable<KeyValuePair<string,string>> listParameters,Type? typeValue=null) {
			if((apiOperation.Method!="GET" && !apiOperation.IsReadsOnly) || apiOperation.TypeResponse==null) {
				throw new ArgumentException(apiOperation.OperationId+" is not a screen: a read that answers with JSON.",nameof(apiOperation));
			}
			if(typeValue!=null && typeValue!=apiOperation.TypeResponse && typeValue!=typeof(System.Text.Json.Nodes.JsonObject)) {
				throw new ArgumentException(apiOperation.OperationId+" answers with a "+apiOperation.TypeResponse.Name+", not a "+typeValue.Name+".",nameof(typeValue));
			}
			KeyValuePair<string,string>[] arrayParameters=listParameters.ToArray();
			string[] arrayMissing=apiOperation.PathTemplate.Split('{').Skip(1).Select(x => x.Split('}')[0]).Where(x => arrayParameters.All(y => y.Key!=x)).ToArray();
			if(arrayMissing.Length>0) {
				throw new ArgumentException(apiOperation.OperationId+" needs "+string.Join(", ",arrayMissing)+".",nameof(listParameters));
			}
			if(!IsWithoutPersonal(apiOperation,arrayParameters.Select(x => x.Key))) {
				throw new ArgumentException(apiOperation.OperationId+" is asked for something personal, which no header holds.",nameof(listParameters));
			}
			Operation=apiOperation;
			TypeValue=typeValue??apiOperation.TypeResponse;
			Text=apiOperation.OperationId+(arrayParameters.Length==0 ? "" : "?")+string.Join("&",arrayParameters.Select(x => Uri.EscapeDataString(x.Key)+"="+Escape(x.Value)));
		}

		///<summary>The screen that this call asks for: the same path values and query, and the members of its body. Null when no header can say it, so that the program asks for the screen itself: something
		///personal is asked for, or the body has more than plain values and lists of them.</summary>
		public static ApiNamedScreen? Of(ApiCall apiCall,Type? typeValue=null) {
			List<KeyValuePair<string,string>> listParameters=(apiCall.PathValues??new Dictionary<string,long>()).Select(x => KeyValuePair.Create(x.Key,x.Value.ToString(CultureInfo.InvariantCulture)))
				.Concat(apiCall.PathTexts??new Dictionary<string,string>()).Concat(apiCall.Query??Array.Empty<KeyValuePair<string,string>>()).ToList();
			if(apiCall.Body!=null) {
				using JsonDocument jsonDocument=JsonDocument.Parse(ApiTransport.SerializeBody(apiCall));
				foreach(JsonProperty jsonProperty in jsonDocument.RootElement.EnumerateObject()) {
					if(!TryGetText(jsonProperty.Value,out string? text)) {
						return null;
					}
					if(text!=null) {
						listParameters.Add(KeyValuePair.Create(jsonProperty.Name,text));
					}
				}
			}
			return IsWithoutPersonal(apiCall.Operation,listParameters.Select(x => x.Key)) ? new ApiNamedScreen(apiCall.Operation,listParameters,typeValue) : null;
		}

		///<summary>Of a POST it must be known which members are personal: it is no GET because of them.</summary>
		private static bool IsWithoutPersonal(ApiOperation apiOperation,IEnumerable<string> names) {
			return apiOperation.Personal==null ? apiOperation.Method=="GET" : !names.Any(x => apiOperation.Personal.Contains(x));
		}

		///<summary>A member of a body as a parameter has it: a list with commas. text: null for a member that asks for nothing.</summary>
		private static bool TryGetText(JsonElement jsonElement,out string? text) {
			text=null;
			switch(jsonElement.ValueKind) {
				case JsonValueKind.Null:
					return true;
				case JsonValueKind.String:
					text=jsonElement.GetString();
					return true;
				case JsonValueKind.Number:
				case JsonValueKind.True:
				case JsonValueKind.False:
					text=jsonElement.GetRawText();
					return true;
				case JsonValueKind.Array:
					List<string> listTexts=new List<string>();
					foreach(JsonElement jsonElementOne in jsonElement.EnumerateArray()) {
						if(jsonElementOne.ValueKind==JsonValueKind.Array || !TryGetText(jsonElementOne,out string? textOne) || textOne==null || textOne.Contains(',')) {
							return false;
						}
						listTexts.Add(textOne);
					}
					text=string.Join(",",listTexts);
					return true;
				default:
					return false;
			}
		}

		///<summary>As in a query; what the API reads literally stays legible.</summary>
		private static string Escape(string value) {
			return Uri.EscapeDataString(value).Replace("%2C",",").Replace("%24Saved",KEY_SAVED);
		}

		public override string ToString() {
			return Text;
		}
	}

	///<summary>What became of the screen that a save named. The save itself is done in every case.</summary>
	public enum ApiNamedScreenOutcome {
		///<summary>It is in the answer.</summary>
		There,
		///<summary>It took too long or is too large: the program asks for it.</summary>
		LeftOut,
		///<summary>The user may not see it: the program does not ask for it.</summary>
		NotAllowed,
		///<summary>It could not be read (Code says why): the program asks for it.</summary>
		Failed,
		///<summary>The answer says nothing usable of it: an API that does not know the header, a header that would have been too long, or a broken part of the answer. The program asks for it.</summary>
		NotAnswered
	}

	///<summary>The screen in a save's answer, or why it is not there.</summary>
	public sealed class ApiNamedScreenAnswer {
		public ApiNamedScreen Screen { get; }
		public ApiNamedScreenOutcome Outcome { get; }
		///<summary>With There: how new the screen is. The save's own AsOf (ApiResponse.AsOf) says what it must have.</summary>
		public ApiAsOf? AsOf { get; private set; }
		///<summary>With There: the screen's version for the next question (ApiCall.IfNoneMatch); "" when it has none.</summary>
		public string ETag { get; private set; }="";
		///<summary>With Failed: the problem's code.</summary>
		public string Code { get; private set; }="";
		private object? _value;
		///<summary>Whether the program has to ask for the screen itself.</summary>
		public bool IsToAsk => Outcome!=ApiNamedScreenOutcome.There && Outcome!=ApiNamedScreenOutcome.NotAllowed;

		private ApiNamedScreenAnswer(ApiNamedScreen apiNamedScreen,ApiNamedScreenOutcome apiNamedScreenOutcome) {
			Screen=apiNamedScreen;
			Outcome=apiNamedScreenOutcome;
		}

		internal static ApiNamedScreenAnswer MakeNotAnswered(ApiNamedScreen apiNamedScreen) {
			return new ApiNamedScreenAnswer(apiNamedScreen,ApiNamedScreenOutcome.NotAnswered);
		}

		///<summary>The screen, as its GET would have answered. T: ApiNamedScreen.TypeValue. Throws InvalidOperationException when it is not there.</summary>
		public T GetValue<T>() where T:class {
			if(Outcome!=ApiNamedScreenOutcome.There) {
				throw new InvalidOperationException(Screen.Operation.OperationId+" is not in the save's answer: "+Outcome+".");
			}
			return (T)_value!;
		}

		///<summary>The member Screen of a save's answer. Whatever is wrong with it, the save is done: it is then NotAnswered, and problem says why, for the log, without a value of the answer
		///("" for an answer without the member, as an API gives that does not know the header).</summary>
		internal static ApiNamedScreenAnswer Read(ReadOnlySpan<byte> spanAnswer,ApiNamedScreen apiNamedScreen,out string problem) {
			problem="";
			try {
				Utf8JsonReader utf8JsonReader=new Utf8JsonReader(spanAnswer);
				if(!utf8JsonReader.Read() || utf8JsonReader.TokenType!=JsonTokenType.StartObject || !TryFindScreen(ref utf8JsonReader)) {
					return MakeNotAnswered(apiNamedScreen);
				}
				if(utf8JsonReader.TokenType!=JsonTokenType.StartObject) {
					problem="it is no object";
					return MakeNotAnswered(apiNamedScreen);
				}
				string operationId="";
				string result="";
				string eTag="";
				string asOfText="";
				string code="";
				ReadOnlySpan<byte> spanBody=default;
				while(utf8JsonReader.Read() && utf8JsonReader.TokenType==JsonTokenType.PropertyName) {
					string name=utf8JsonReader.GetString()!;
					utf8JsonReader.Read();
					if(name=="Body") {
						int start=(int)utf8JsonReader.TokenStartIndex;
						utf8JsonReader.Skip();
						spanBody=spanAnswer.Slice(start,(int)utf8JsonReader.BytesConsumed-start);
						continue;
					}
					string text=utf8JsonReader.TokenType==JsonTokenType.String ? utf8JsonReader.GetString()! : "";
					utf8JsonReader.Skip();
					switch(name) {
						case "Operation": operationId=text; break;
						case "Result": result=text; break;
						case "ETag": eTag=text; break;
						case "AsOf": asOfText=text; break;
						case "Code": code=text; break;
					}
				}
				if(operationId!=apiNamedScreen.Operation.OperationId) {
					problem="it is another screen";
					return MakeNotAnswered(apiNamedScreen);
				}
				switch(result) {
					case "LeftOut":
						return new ApiNamedScreenAnswer(apiNamedScreen,ApiNamedScreenOutcome.LeftOut);
					case "NotAllowed":
						return new ApiNamedScreenAnswer(apiNamedScreen,ApiNamedScreenOutcome.NotAllowed);
					case "Failed":
						return new ApiNamedScreenAnswer(apiNamedScreen,ApiNamedScreenOutcome.Failed) { Code=ApiTransport.Clean(code,80,isCode:true) };
					case "There":
						break;
					default:
						problem="its Result is not known";
						return MakeNotAnswered(apiNamedScreen);
				}
				ApiAsOf? asOf=ApiAnswerSays.ParseAsOf(asOfText);
				if(asOf==null) {
					problem="it does not say how new it is";
					return MakeNotAnswered(apiNamedScreen);
				}
				object? value=spanBody.IsEmpty ? null : JsonSerializer.Deserialize(spanBody,apiNamedScreen.TypeValue,ApiJson.Options);
				if(value==null) {
					problem="it is empty";
					return MakeNotAnswered(apiNamedScreen);
				}
				return new ApiNamedScreenAnswer(apiNamedScreen,ApiNamedScreenOutcome.There) { AsOf=asOf,ETag=ApiAnswerSays.IsETag(eTag) ? eTag : "",_value=value };
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException) {//the second: a text that is not UTF-8
				problem="it could not be read ("+ex.GetType().Name+")";
				return MakeNotAnswered(apiNamedScreen);
			}
		}

		///<summary>From the answer's first token to the value of its own member Screen.</summary>
		private static bool TryFindScreen(ref Utf8JsonReader utf8JsonReader) {
			while(utf8JsonReader.Read() && utf8JsonReader.TokenType==JsonTokenType.PropertyName) {
				bool isScreen=utf8JsonReader.ValueTextEquals(ApiAnswerSays.MEMBER_SCREEN);
				utf8JsonReader.Read();
				if(isScreen) {
					return true;
				}
				utf8JsonReader.Skip();
			}
			return false;
		}
	}

	///<summary>Server-Timing: where the server's time went, in milliseconds: caller, wait, db (its description is the number of statements), screen, total. For measuring only: any part may be missing.
	///Read from the text when somebody asks.</summary>
	public sealed class ApiServerTiming {
		private const int MAX_CHARS=1000;
		public string Text { get; }

		internal ApiServerTiming(string text) {
			Text=ApiTransport.CleanText(text,MAX_CHARS);
		}

		///<summary>The milliseconds of a part, null when it is missing or no number.</summary>
		public double? GetMs(string part) {
			return double.TryParse(GetParameter(part,"dur"),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double ms) ? ms : (double?)null;
		}

		///<summary>How many statements the server sent to its database, null when it does not say.</summary>
		public int? GetCountStatements() {
			return int.TryParse(GetParameter("db","desc"),NumberStyles.None,CultureInfo.InvariantCulture,out int count) ? count : (int?)null;
		}

		private string GetParameter(string part,string name) {
			foreach(string entry in Text.Split(',')) {
				string[] arrayPieces=entry.Split(';').Select(x => x.Trim()).ToArray();
				if(arrayPieces[0]==part) {
					return arrayPieces.Skip(1).Where(x => x.StartsWith(name+"=",StringComparison.OrdinalIgnoreCase)).Select(x => x.Substring(name.Length+1).Trim('"')).FirstOrDefault()??"";
				}
			}
			return "";
		}
	}

	///<summary>The headers of both sides, and how they are read.</summary>
	public static class ApiAnswerSays {
		public const string HEADER_AS_OF="Openpms-As-Of";
		public const string HEADER_SCREEN="Openpms-Screen";
		public const string HEADER_SERVER_TIMING="Server-Timing";
		internal const string MEMBER_SCREEN="Screen";

		///<summary>"7f3a9c21.81234", or null for anything else: letters and digits, a dot, a whole number.</summary>
		internal static ApiAsOf? ParseAsOf(string text) {
			int indexDot=text.IndexOf('.');
			if(indexDot<1 || indexDot>ApiAsOf.MaxSeriesChars || !text.Take(indexDot).All(x => char.IsAsciiLetterOrDigit(x))
				|| !long.TryParse(text.AsSpan(indexDot+1),NumberStyles.None,CultureInfo.InvariantCulture,out long num))
			{
				return null;
			}
			return new ApiAsOf(text.Substring(0,indexDot),num);
		}

		///<summary>How new the answer is; null when it does not say, or says it more than once or in another form. isThere: the header was there.</summary>
		internal static ApiAsOf? GetAsOf(HttpResponseHeaders httpResponseHeaders,out bool isThere) {
			isThere=httpResponseHeaders.TryGetValues(HEADER_AS_OF,out IEnumerable<string>? enumerableValues);
			if(!isThere) {
				return null;
			}
			string[] arrayValues=enumerableValues!.ToArray();
			return arrayValues.Length==1 ? ParseAsOf(arrayValues[0].Trim()) : null;
		}

		internal static ApiServerTiming? GetServerTiming(HttpResponseHeaders httpResponseHeaders) {
			return httpResponseHeaders.TryGetValues(HEADER_SERVER_TIMING,out IEnumerable<string>? enumerableValues) ? new ApiServerTiming(string.Join(",",enumerableValues)) : null;
		}

		internal static bool IsETag(string text) {
			return EntityTagHeaderValue.TryParse(text,out EntityTagHeaderValue? _) && text!="*";
		}
	}
}
