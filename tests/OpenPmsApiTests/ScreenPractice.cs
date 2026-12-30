// API-READS, piece S3 (docs/specs/api-reads.md, sections 4 and 15): what the stand-ins of all screens share: one question's answer with its version and the number up to which it holds, held back or
// refused as a test wants, and the same answer inside that of a save which names the screen. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	internal abstract class ScreenPractice {
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };
		private readonly FakeApiServer _fakeApiServer;
		private long _num=100;
		private int _countReading;
		///<summary>While set, the answers wait for it.</summary>
		public volatile ManualResetEventSlim? HoldReads;
		public volatile bool IsDown;
		///<summary>Of the problem that is answered in place of the screen; "" for none.</summary>
		public volatile string CodeRefusal="";

		protected ScreenPractice(FakeApiServer fakeApiServer) {
			_fakeApiServer=fakeApiServer;
			fakeApiServer.AsOf="s1.100";
			fakeApiServer.FuncRaw=Answer;
			fakeApiServer.FuncScreen=MakeScreen;
		}

		public long Num => Interlocked.Read(ref _num);
		public bool IsReading => Volatile.Read(ref _countReading)>0;

		///<summary>Something was changed; its number.</summary>
		public long Change() {
			long num=Interlocked.Increment(ref _num);
			_fakeApiServer.AsOf="s1."+num.ToString(CultureInfo.InvariantCulture);
			return num;
		}

		///<summary>Whether the path, without its query, is that of the screen.</summary>
		protected abstract bool IsOfScreen(string path);

		///<summary>Null: there is no such thing. path: "" for the answer inside a save, whose parameters are all in dictQuery. jsonObjectSaved: that save's own answer.</summary>
		protected abstract JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved);

		private static FakeRawAnswer MakeProblem(int status,string code) {
			if(status==503 && code=="") {//as the service answers while its database is away; the pictures show it
				return new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503,\"code\":\"database_unavailable\"}") };
			}
			return new FakeRawAnswer { Status=status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="Not now.",["status"]=status,["code"]=code=="" ? null : code }.ToJsonString()) };
		}

		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			string[] arrayParts=recordedRequest.PathAndQuery.Split('?');
			if(recordedRequest.Method!="GET" || !IsOfScreen(arrayParts[0])) {
				return null;
			}
			Interlocked.Increment(ref _countReading);
			try {
				HoldReads?.Wait(TimeSpan.FromSeconds(20));
				if(IsDown) {
					return MakeProblem(503,"");
				}
				if(CodeRefusal!="") {
					return MakeProblem(403,CodeRefusal);
				}
				string asOf="s1."+Num.ToString(CultureInfo.InvariantCulture);
				JsonObject? jsonObject=Make(arrayParts[0],ReadQuery(arrayParts.Length>1 ? arrayParts[1] : ""),null);
				if(jsonObject==null) {
					return MakeProblem(404,"");
				}
				string eTag=FakeSetupListsApi.ETagOf(jsonObject);
				bool isUnchanged=recordedRequest.GetHeader("If-None-Match")==eTag;
				return new FakeRawAnswer { Status=isUnchanged ? 304 : 200,Body=isUnchanged ? new byte[0] : Encoding.UTF8.GetBytes(jsonObject.ToJsonString()),
					DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]=asOf,["ETag"]=eTag } };
			}
			finally {
				Interlocked.Decrement(ref _countReading);
			}
		}

		private string? MakeScreen(string header,RecordedRequest recordedRequest,string bodySaved) {
			JsonObject? jsonObject=Make("",ReadQuery(header.Split('?')[1]),bodySaved=="" ? null : JsonNode.Parse(bodySaved) as JsonObject);
			if(jsonObject==null) {//the save took it away
				return new JsonObject { ["Operation"]=header.Split('?')[0],["Result"]="Failed",["Code"]="not_found" }.ToJsonString();
			}
			return new JsonObject { ["Operation"]=header.Split('?')[0],["Result"]="There",["AsOf"]="s1."+Num.ToString(CultureInfo.InvariantCulture),["ETag"]=FakeSetupListsApi.ETagOf(jsonObject),
				["Body"]=jsonObject }.ToJsonString();
		}

		///<summary>With its members that are null, as the API sends them.</summary>
		public static JsonObject ToNode(object value) {
			return JsonSerializer.SerializeToNode(value,value.GetType(),_jsonSerializerOptions)!.AsObject();
		}

		public static JsonArray ToArray(IEnumerable<JsonObject> listObjects) {
			return new JsonArray(listObjects.Select(x => (JsonNode)x).ToArray());
		}

		public static Dictionary<string,string> ReadQuery(string query) {
			return query.Split('&').Where(x => x!="").Select(x => x.Split('=')).ToDictionary(x => x[0],x => Uri.UnescapeDataString(x[1]));
		}
	}
}
