// What a server of the OpenPMS API that a practice may still run takes and answers (ReleasedServers, made by tools/api-client/released_server.py): every request that the program builds in a test is held
// against it. Such a server refuses a member that it does not know, and nothing else would say so before a practice does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	public sealed class ReleasedServer {
		///<summary>The oldest server that this program works with.</summary>
		public const string VersionOldest="1.0.0";
		private static readonly Lazy<ReleasedServer> _oldest=new Lazy<ReleasedServer>(() => new ReleasedServer(File.ReadLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests",
			"ReleasedServers",VersionOldest+".txt"))));
		public static ReleasedServer Oldest => _oldest.Value;

		///<summary>What the program asks only of a later server, and how it knows one: "operation member" ("operation ?name" for a word of the address, "operation" for the whole operation). In a test it goes
		///only when the test plays such a server. The values as they were read ("NoteOld") are ChangedWhole's, for every save.</summary>
		private static readonly Dictionary<string,Func<bool>> _dictLater=new Dictionary<string,Func<bool>> {
			["postCanadianEob"]=() => ApiClaims.FuncIsCanadaServedOverride?.Invoke()==true,
			["acknowledgeClearinghouseReport ImportAgain"]=IsImportAgainPlayed,
			["listClearinghouseConnectors ?ReportsOnly"]=IsImportAgainPlayed,
			["listClearinghouseConnectors ?DecidedDays"]=IsImportAgainPlayed,
			["saveImageShares"]=IsImageSharesPlayed,
			["fileCapture ViewOfDocNum"]=IsImageSharesPlayed,
			["getImagesModule ?CompareDocNums"]=IsImageSharesPlayed,
			["getImagesModule ?ComparePoints"]=IsImageSharesPlayed,
			["getDocumentFile ?Drawn"]=IsImageSharesPlayed,
			["getDocumentFile ?Longest"]=IsImageSharesPlayed,
			["getMountThumbnail ?Drawn"]=IsImageSharesPlayed,
			["getMountThumbnail ?Longest"]=IsImageSharesPlayed,
			//The HL7 exchange: every way there asks Hl7Calls.IsExchanged first.
			["sendHl7Charges"]=IsHl7Played,
			["retryHL7Msg"]=IsHl7Played,
			["saveHL7Def AllowedAddresses"]=IsHl7Played,
			["createRxPat Answers"]=IsAllergyAskedPlayed,
			["createRxPat AllergiesSeen"]=IsAllergyAskedPlayed,
			["createRxPat RxAlertsSeen"]=IsAllergyAskedPlayed,
			["updateRxPat RxAlertsSeen"]=IsAllergyAskedPlayed,
			["updateRxPat Answers"]=IsAllergyAskedPlayed,
			["updateRxPat AllergiesSeen"]=IsAllergyAskedPlayed,
			["printRxPats Answers"]=IsAllergyAskedPlayed,
			["printRxPats AllergiesSeen"]=IsAllergyAskedPlayed,
			["printRxPats CheckOnly"]=IsAllergyAskedPlayed,
			//Server 1.0.0 passes over it and starts the run, which deletes: only with TransfersChecked (BillingChargesClient.PreviewFamilyBalancer).
			["runFamilyBalancer PreviewOnly"]=() => FakeBillingChargesApi.IsTransfersCheckedListed,
			//What a computer keeps: only to a server that lists KeptOnComputer on /computers (KeptOnComputerCounter.Make).
			["recordComputerHeartbeat CardAnswersKept"]=() => _hashSetPlayed.Contains("recordComputerHeartbeat CardAnswersKept"),
			["recordComputerHeartbeat ClockPunchesKept"]=() => _hashSetPlayed.Contains("recordComputerHeartbeat ClockPunchesKept"),
			["recordComputerHeartbeat KeptBy"]=() => _hashSetPlayed.Contains("recordComputerHeartbeat KeptBy"),
			//An eForm imported as it is stored: only to a server that says ImportsByItself or ImportsUnasked on /eforms (EFormImport.IsImportedFromForm).
			["importPatientForm FromForm"]=() => _hashSetPlayed.Contains("importPatientForm FromForm"),
			//One reckoning of the payment plans: every way there asks PayPlanReckoning.IsServed first.
			["createIncomeTransfer PayPlanNum"]=IsPayPlanReckoningPlayed,
			["createIncomeTransfer Logic=PayPlan"]=IsPayPlanReckoningPlayed,
			["deletePayPlanCharges Answers"]=IsPayPlanReckoningPlayed,
			["updatePayPlanCharge Answers"]=IsPayPlanReckoningPlayed,
			["savePayment PreviewOnly"]=IsPayPlanReckoningPlayed,
			["savePayment PlanOverpayments"]=IsPayPlanReckoningPlayed,
			//A payment typed before its ERA: TypedPayments.IsServed, and for EraFinished an ERA that was answered with MayBeFinished or Finished.
			["previewEraClaim TakesSamePayment"]=IsTypedPaymentsPlayed,
			["receiveEraClaim TakesSamePayment"]=IsTypedPaymentsPlayed,
			["splitEraClaim TakesSamePayment"]=IsTypedPaymentsPlayed,
			["updateEtransNote EraFinished"]=IsTypedPaymentsPlayed,
			["updateEtransNote ClaimsSettled"]=IsEnteredShortPlayed,
			["getEraList ?EnteredShortOnly"]=IsEnteredShortPlayed,
			//Goes only as the answer to the server's own question (confirm_required), so never to one that doesn't ask.
			["saveProgramLink Confirm"]=() => true,
			//At every sign-in, whatever the server: 1.0.0 leaves aside what it doesn't know in this body (SignInBody in its source: "stays no error").
			["createAuthSession ClientVersion"]=() => true,
		};

		private static bool IsPayPlanReckoningPlayed() {
			return OpenPmsDentalBusiness.Api.Ledger.PayPlanReckoning.FuncIsServedOverride?.Invoke()==true;
		}

		private static readonly HashSet<string> _hashSetPlayed=new HashSet<string>(StringComparer.Ordinal);

		///<summary>For a test whose server is a later one, with these of _dictLater.</summary>
		public static IDisposable PlayLater(params string[] arrayLater) {
			string[] arrayUnknown=arrayLater.Where(x => !_dictLater.ContainsKey(x)).ToArray();
			if(arrayUnknown.Length>0) {
				throw new ArgumentException("Not in the list of what only a later server takes: "+string.Join(", ",arrayUnknown));
			}
			_hashSetPlayed.UnionWith(arrayLater);
			return new Played(arrayLater);
		}

		private sealed class Played:IDisposable {
			private readonly string[] _arrayLater;

			public Played(string[] arrayLater) {
				_arrayLater=arrayLater;
			}

			public void Dispose() {
				_hashSetPlayed.ExceptWith(_arrayLater);
			}
		}

		private static bool IsAllergyAskedPlayed() {
			return OpenPmsDentalBusiness.Api.Clinical.PrescriptionSaves.FuncIsAllergyAskedOverride?.Invoke()==true;
		}

		private static bool IsHl7Played() {
			return new[] { OpenPmsDentalBusiness.Api.Hl7Exchange.Definition,OpenPmsDentalBusiness.Api.Hl7Exchange.EcwOlder }.Any(x => OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride?.Invoke(x)==true);
		}

		///<summary>For a test that sends what no window does, to see it refused.</summary>
		public static IDisposable Allow(string problem) {
			_dictionaryAllowed[problem]=true;
			return new Allowed(problem);
		}

		private static readonly ConcurrentDictionary<string,bool> _dictionaryAllowed=new ConcurrentDictionary<string,bool>(StringComparer.Ordinal);

		private sealed class Allowed:IDisposable {
			private readonly string _problem;

			public Allowed(string problem) {
				_problem=problem;
			}

			public void Dispose() {
				_dictionaryAllowed.TryRemove(_problem,out _);
			}
		}

		///<summary>ERA-AGAIN: the deleted ERAs that come back.</summary>
		private static bool IsImportAgainPlayed() {
			return OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient.FuncIsImportAgainServedOverride?.Invoke()==true;
		}

		private static bool IsEnteredShortPlayed() {
			return OpenPmsDentalBusiness.Api.ClaimsArea.EnteredShort.FuncIsServedOverride?.Invoke()==true;
		}

		private static bool IsTypedPaymentsPlayed() {
			return OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.FuncIsServedOverride?.Invoke()==true;
		}

		private static bool IsImageSharesPlayed() {
			return OpenPmsDentalBusiness.Api.ImagesArea.ImageShareCalls.FuncIsServedOverride?.Invoke()==true;
		}

		///<summary>What a test found, kept too: a window or a task may take the exception for a refusal of the server.</summary>
		private static readonly ConcurrentQueue<string> _queueFound=new ConcurrentQueue<string>();
		private readonly Dictionary<string,JsonObject> _dictOperations=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		private readonly Dictionary<string,JsonNode> _dictSchemas=new Dictionary<string,JsonNode>(StringComparer.Ordinal);

		public ReleasedServer(IEnumerable<string> enumerableLines) {
			foreach(JsonObject jsonObject in enumerableLines.Where(x => x!="" && x[0]!='#').Select(x => JsonNode.Parse(x)!.AsObject())) {
				if(jsonObject["Operation"] is JsonNode jsonNodeOperation) {
					_dictOperations.Add((string)jsonNodeOperation!,jsonObject);
				}
				else {
					_dictSchemas.Add((string)jsonObject["Schema"]!,jsonObject["Shape"]!);
				}
			}
		}

		#region Every request of the tests
		///<summary>From now on, until the process ends, every request is looked at just before it goes, whatever answers it. AssertNothingFound at the end.</summary>
		public static void WatchRequests() {
			ApiTransport.ActionSendingForTests=apiCall => {
				if(!ApiOperations.All.Contains(apiCall.Operation)) {
					return;//one that a test made up
				}
				List<string> listProblems=Oldest.FindProblems(apiCall);
				if(listProblems.Count>0) {
					string text="Server "+VersionOldest+" refuses this: "+string.Join("; ",listProblems)+". Send it only to a server that is known to take it (ChangedWhole.WithOld, ApiRouting.IsFeatureServed).";
					_queueFound.Enqueue(text);
					throw new AssertFailedException(text);
				}
			};
		}

		public static void AssertNothingFound() {
			List<string> listFound=new List<string>();
			while(_queueFound.TryDequeue(out string? text)) {
				listFound.Add(text);
			}
			if(listFound.Count>0) {
				throw new AssertFailedException(string.Join("\r\n",listFound.Distinct()));
			}
		}
		#endregion Every request of the tests

		///<summary>What this server does not know of a request.</summary>
		public List<string> FindProblems(ApiCall apiCall) {
			string operationId=apiCall.Operation.OperationId;
			List<string> listUnknown=new List<string>();
			if(!_dictOperations.TryGetValue(operationId,out JsonObject? jsonObject)) {
				return IsPlayed(operationId,"") ? listUnknown : new List<string> { operationId };
			}
			JsonObject? jsonObjectQuery=jsonObject["Query"]?.AsObject();
			foreach(KeyValuePair<string,string> keyValuePair in apiCall.Query??Array.Empty<KeyValuePair<string,string>>()) {
				if(keyValuePair.Key!="Cursor" && (jsonObjectQuery==null || !jsonObjectQuery.ContainsKey(keyValuePair.Key))) {//Cursor comes from the server itself, in its link to the next page
					listUnknown.Add("?"+keyValuePair.Key);
				}
			}
			if(apiCall.Body!=null && apiCall.FilePart==null && apiCall.Operation.IsBodyOptional && jsonObject["Body"]==null) {
				listUnknown.Add(BODY);
			}
			if(apiCall.Body!=null && jsonObject["Body"] is JsonNode jsonNodeBody) {
				JsonNode? jsonNodeSent=JsonSerializer.SerializeToNode(apiCall.Body,apiCall.Body.GetType(),ApiJson.Options);
				foreach(string name in apiCall.NullFields??Array.Empty<string>()) {//written as null, as the transport does
					jsonNodeSent![name]=null;
				}
				FindUnknown(jsonNodeBody,jsonNodeSent,"",listUnknown);
			}
			return listUnknown.Distinct().Where(x => !IsPlayed(operationId,x)).Select(x => operationId+" "+x).ToList();
		}

		///<summary>A body at all, for an operation that takes none there.</summary>
		private const string BODY="(body)";

		private static bool IsPlayed(string operationId,string member) {
			return ((member.EndsWith("Old",StringComparison.Ordinal) || member=="ETags" || member==BODY) && ChangedWhole.FuncIsAsReadComparedOverride?.Invoke()==true)
				|| _dictionaryAllowed.ContainsKey(operationId+" "+member)
				|| (_dictLater.TryGetValue((operationId+" "+member).TrimEnd(),out Func<bool>? func) && func());
		}

		private JsonNode? Resolve(JsonNode? shape) {
			for(int i=0;i<20 && shape is JsonValue && ((string)shape!).StartsWith("#",StringComparison.Ordinal);i++) {
				shape=_dictSchemas.GetValueOrDefault(((string)shape!).Substring(1));
			}
			return shape;
		}

		private void FindUnknown(JsonNode? shape,JsonNode? value,string path,List<string> listUnknown) {
			shape=Resolve(shape);
			if(shape is JsonArray jsonArrayShape) {
				foreach(JsonNode? jsonNode in value as JsonArray??new JsonArray()) {
					FindUnknown(jsonArrayShape[0],jsonNode,path+"[]",listUnknown);
				}
				return;
			}
			if(!(shape is JsonObject jsonObjectShape)) {
				return;//a value, or what the specification leaves open
			}
			if(jsonObjectShape["values"] is JsonArray jsonArrayValues) {
				if(value is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) && !jsonArrayValues.Any(x => (string?)x==text)) {
					listUnknown.Add(path+"="+text);
				}
				return;
			}
			if(!(value is JsonObject jsonObjectValue)) {
				return;
			}
			JsonObject jsonObjectMembers=jsonObjectShape["members"]!.AsObject();
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectValue) {
				string pathMember=path=="" ? keyValuePair.Key : path+"."+keyValuePair.Key;
				if(jsonObjectMembers.ContainsKey(keyValuePair.Key)) {
					FindUnknown(jsonObjectMembers[keyValuePair.Key],keyValuePair.Value,pathMember,listUnknown);
				}
				else if(jsonObjectShape["open"]==null) {
					listUnknown.Add(pathMember);
				}
			}
		}

		#region The generated client as it stands
		public bool IsKnown(string operationId) {
			return _dictOperations.ContainsKey(operationId);
		}

		public static bool IsLaterKnown(string operationId) {
			return _dictLater.ContainsKey(operationId);
		}

		public string GetCall(string operationId) {
			return (string)_dictOperations[operationId]["Call"]!;
		}

		public bool IsIfMatchTaken(string operationId) {
			return _dictOperations[operationId]["IfMatch"]!=null;
		}

		///<summary>The members of answers that the client demands and this server does not always send: such an answer could not be read at all.</summary>
		public IEnumerable<string> FindDemanded(ApiOperation apiOperation) {
			return apiOperation.TypeResponse==null ? Enumerable.Empty<string>() : Walk(_dictOperations[apiOperation.OperationId]["Answer"],apiOperation.TypeResponse,
				(shape,name,isRequired,_) => isRequired && !shape["required"]!.AsArray().Any(x => (string?)x==name));
		}

		///<summary>The members that a request of the client has in any case, and this server does not know.</summary>
		public IEnumerable<string> FindAlwaysSent(ApiOperation apiOperation) {
			return apiOperation.TypeRequest==null ? Enumerable.Empty<string>() : Walk(_dictOperations[apiOperation.OperationId]["Body"],apiOperation.TypeRequest,
				(shape,name,isRequired,isNullAtFirst) => !shape["members"]!.AsObject().ContainsKey(name) && shape["open"]==null && (isRequired || !isNullAtFirst));
		}

		private IEnumerable<string> Walk(JsonNode? shape,Type type,Func<JsonObject,string,bool,bool,bool> funcIsFault) {
			List<string> listFound=new List<string>();
			Walk(shape,type,"",new HashSet<(Type,string)>(),funcIsFault,listFound);
			return listFound;
		}

		private void Walk(JsonNode? shape,Type type,string path,HashSet<(Type,string)> hashSetSeen,Func<JsonObject,string,bool,bool,bool> funcIsFault,List<string> listFound) {
			string nameShape=shape is JsonValue jsonValue ? (string)jsonValue! : "";
			shape=Resolve(shape);
			type=Nullable.GetUnderlyingType(type)??type;
			if(shape is JsonArray jsonArray && type.IsGenericType) {
				Walk(jsonArray[0],type.GetGenericArguments()[0],path+"[]",hashSetSeen,funcIsFault,listFound);
				return;
			}
			if(!(shape is JsonObject jsonObject) || jsonObject["members"]==null || type.Namespace!=typeof(ApiOperation).Namespace || !type.IsClass || !hashSetSeen.Add((type,nameShape=="" ? path : nameShape))) {
				return;
			}
			object objectNew=Activator.CreateInstance(type)!;
			foreach(System.Reflection.PropertyInfo propertyInfo in type.GetProperties()) {
				if(!(propertyInfo.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute),false).FirstOrDefault() is System.Text.Json.Serialization.JsonPropertyNameAttribute attribute)) {
					continue;
				}
				string pathMember=path=="" ? attribute.Name : path+"."+attribute.Name;
				if(funcIsFault(jsonObject,attribute.Name,propertyInfo.IsDefined(typeof(System.Text.Json.Serialization.JsonRequiredAttribute),false),propertyInfo.GetValue(objectNew)==null)) {
					listFound.Add(pathMember);
				}
				Walk(jsonObject["members"]![attribute.Name],propertyInfo.PropertyType,pathMember,hashSetSeen,funcIsFault,listFound);
			}
		}
		#endregion The generated client as it stands
	}
}
