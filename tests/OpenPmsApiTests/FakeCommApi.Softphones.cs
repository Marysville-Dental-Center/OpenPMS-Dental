// CRM-3c: the fake API's softphone records (comm/softphones/{ComputerNum}, getCommSoftphone and updateCommSoftphone): 404 for a workstation
// without one; a PUT with Setup or Phone Extension that needs If-Match once the record exists (412 otherwise) and creates it when there is none
// (sent without If-Match). Only DialPrefix is looked at. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeCommApi {
		private readonly Dictionary<long,int> _dictSoftphoneVersions=new Dictionary<long,int>();

		///<summary>The workstations' softphone records by ComputerNum.</summary>
		public Dictionary<long,CommSoftphone> DictSoftphones { get; }=new Dictionary<long,CommSoftphone>();
		///<summary>The body of the last updateCommSoftphone and whether it came with If-Match.</summary>
		public string LastSoftphoneUpdateBody { get; private set; }="";
		public string LastSoftphoneIfMatch { get; private set; }="";

		public void AddSoftphone(long computerNum,string? dialPrefix) {
			DictSoftphones[computerNum]=new CommSoftphone { ComputerNum=computerNum,Server="pbx.example.com",Transport="Tls",DialPrefix=dialPrefix };
			_dictSoftphoneVersions[computerNum]=1;
		}

		///<summary>Another computer changed the record: its ETag changes.</summary>
		public void ChangeSoftphoneElsewhere(long computerNum,string? dialPrefix) {
			DictSoftphones[computerNum].DialPrefix=dialPrefix;
			_dictSoftphoneVersions[computerNum]++;
		}

		private string SoftphoneETag(long computerNum) {
			return "\"sp-"+computerNum.ToString(CultureInfo.InvariantCulture)+"-v"+_dictSoftphoneVersions[computerNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private (int,string,string,string,bool,bool) AnswerSoftphone(RecordedRequest recordedRequest,long userNum,string method,long computerNum) {
			bool exists=DictSoftphones.ContainsKey(computerNum);
			if(method=="GET") {
				if(!exists) {
					return Problem(404,"not_found","This workstation has no softphone.");
				}
				return JsonWithETag(200,DictSoftphones[computerNum],SoftphoneETag(computerNum));
			}
			if(method!="PUT") {
				return Problem(405,"method_not_allowed","Not allowed.");
			}
			if(!Has(userNum,"Setup") && !Has(userNum,"PhoneExtension")) {
				return Problem(403,"not_granted","Not permitted.");
			}
			LastSoftphoneUpdateBody=recordedRequest.Body;
			LastSoftphoneIfMatch=recordedRequest.GetHeader("If-Match");
			if(exists && LastSoftphoneIfMatch!=SoftphoneETag(computerNum)) {
				return Problem(412,"precondition_failed","The softphone settings changed since they were read.");
			}
			string? dialPrefix=null;
			using(JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body)) {
				if(jsonDocument.RootElement.TryGetProperty("DialPrefix",out JsonElement jsonElement) && jsonElement.ValueKind==JsonValueKind.String) {
					dialPrefix=jsonElement.GetString();
				}
			}
			if(!exists) {
				AddSoftphone(computerNum,dialPrefix);
			}
			else {
				DictSoftphones[computerNum].DialPrefix=dialPrefix;
				_dictSoftphoneVersions[computerNum]++;
			}
			return JsonWithETag(200,DictSoftphones[computerNum],SoftphoneETag(computerNum));
		}
	}
}
