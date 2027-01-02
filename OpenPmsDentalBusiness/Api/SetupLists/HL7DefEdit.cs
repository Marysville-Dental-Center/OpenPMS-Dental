// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.11): an HL7 definition with its messages, segments and fields, saved whole through the OpenPMS API
// (saveHL7Def). Its windows keep the tree in memory once the setup lists are routed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using DbHL7Def=OpenPmsDentalBusiness.HL7Def;
using DbHL7DefField=OpenPmsDentalBusiness.HL7DefField;
using DbHL7DefMessage=OpenPmsDentalBusiness.HL7DefMessage;
using DbHL7DefSegment=OpenPmsDentalBusiness.HL7DefSegment;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One HL7 definition being edited through the API: it keeps what the window loaded, and saves the definition as it is.</summary>
	public sealed class HL7DefEdit {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetHL7DefWhole,ApiOperations.SaveHL7Def,ApiOperations.DeleteHL7Def,
			nameof(HL7DefSave.HL7DefNum),"HL7 definition");
		private readonly DbHL7Def _hL7Def;
		private readonly JsonObject? _jsonObjectOld;
		private readonly ModeTxHL7 _modeTxOld;
		///<summary>As they were read; null when they were not, and then none are sent.</summary>
		private List<string>? _listAllowedAddressesOld;

		///<summary>The addresses that may connect over TCP; none: nobody may. Null while they are not known, and then the stored ones stay.</summary>
		public List<string>? ListAllowedAddresses { get; set; }

		///<summary>What the API says of the connection, as it was last read or saved; null when it exchanges nothing for this definition.</summary>
		public HL7DefWholeExchange? Exchange { get; private set; }

		///<summary>hL7Def: a custom definition with its tree, or a built-in one, whose tree the program's code holds and whose row exists only while
		///it is enabled.</summary>
		public HL7DefEdit(DbHL7Def hL7Def) {
			_hL7Def=hL7Def;
			_modeTxOld=hL7Def.ModeTx;
			if(hL7Def.HL7DefNum!=0) {
				_jsonObjectOld=MakeBody(hL7Def);
				if(hL7Def.IsInternal) {
					_jsonObjectOld.Remove(nameof(HL7DefSave.Messages));//not stored
				}
			}
		}

		///<summary>Which messages this definition exchanges.</summary>
		private Hl7Exchange GetExchangeKind() {
			return _hL7Def.InternalType==HL7InternalType.MedLabv2_3 ? Hl7Exchange.MedLab : Hl7Exchange.Definition;
		}

		///<summary>Reads what the definition's row does not have: the connection and the addresses that may connect. Nothing is asked of an API that does not exchange these messages.</summary>
		public void ReadExchange() {
			if(!Hl7.Hl7Calls.IsExchanged(GetExchangeKind())) {
				return;
			}
			if(_hL7Def.HL7DefNum==0) {
				ListAllowedAddresses=new List<string>();
				return;
			}
			JsonObject jsonObject=SetupListsApi.Read(SetupListsApi.GetSession(),Whole,_hL7Def.HL7DefNum).Value!;
			TakeExchange(jsonObject);
			ListAllowedAddresses=(jsonObject[nameof(HL7DefSave.AllowedAddresses)] as JsonArray??new JsonArray()).Select(x => (string?)x??"").Where(x => x!="").ToList();
			_listAllowedAddressesOld=ListAllowedAddresses.ToList();
		}

		private void TakeExchange(JsonObject jsonObject) {
			try {
				Exchange=jsonObject[nameof(HL7DefWhole.Exchange)]?.Deserialize<HL7DefWholeExchange>();
			}
			catch(JsonException ex) {//the definition itself was read or saved
				ApiLog.Write("HL7 definition: the state of the connection could not be read: "+ex.GetType().Name);
				Exchange=null;
			}
		}

		///<summary>The addresses go with the definition only over TCP, and only to an API that exchanges its messages.</summary>
		private void AddAllowedAddresses(JsonObject jsonObject,List<string>? listAllowedAddresses,ModeTxHL7 modeTx) {
			if(listAllowedAddresses!=null && modeTx==ModeTxHL7.TcpIp && GetExchangeKind()==Hl7Exchange.Definition && Hl7.Hl7Calls.IsExchanged(Hl7Exchange.Definition)) {
				jsonObject[nameof(HL7DefSave.AllowedAddresses)]=new JsonArray(listAllowedAddresses.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			}
		}

		///<summary>Saves the definition. passwordTyped: the SFTP password when it was typed, "" to clear it, null to keep the stored one. A built-in one
		///that is not enabled any more loses its row, and its key becomes 0. funcAskSecrets: asks for the password when the server is changed (SecretsAgain.Save).</summary>
		public void Save(string? passwordTyped,Func<IReadOnlyList<SecretNeeded>,IReadOnlyList<string>?>? funcAskSecrets=null) {
			JsonObject? jsonObjectOld=(JsonObject?)_jsonObjectOld?.DeepClone();
			if(jsonObjectOld!=null && ListAllowedAddresses!=null) {
				AddAllowedAddresses(jsonObjectOld,_listAllowedAddressesOld,_modeTxOld);
			}
			_hL7Def.HL7DefNum=SecretsAgain.Save(dictTyped => {
				JsonObject jsonObject=MakeBody(_hL7Def);
				AddAllowedAddresses(jsonObject,ListAllowedAddresses,_hL7Def.ModeTx);
				if(passwordTyped!=null) {
					jsonObject[nameof(HL7DefSave.SftpPassword)]=passwordTyped;
				}
				if(dictTyped.TryGetValue(nameof(HL7DefSave.SftpPassword),out string? passwordAgain)) {
					jsonObject[nameof(HL7DefSave.SftpPassword)]=passwordAgain;
				}
				return SetupListsApi.SaveWhole(Whole,this,jsonObject,jsonObjectOld,isDeletedByIt:_hL7Def.IsInternal && !_hL7Def.IsEnabled,actionAnswer:TakeExchange);
			},funcAskSecrets);
		}

		///<summary>Adds a definition with its whole tree, for Copy and Duplicate: none of its rows has a key yet, whatever the original's are.</summary>
		internal static long SaveNew(DbHL7Def hL7Def) {
			hL7Def.HL7DefNum=0;
			foreach(DbHL7DefMessage hL7DefMessage in hL7Def.hl7DefMessages) {
				hL7DefMessage.HL7DefMessageNum=0;
				foreach(DbHL7DefSegment hL7DefSegment in hL7DefMessage.ListHL7DefSegments??new List<DbHL7DefSegment>()) {
					hL7DefSegment.HL7DefSegmentNum=0;
					hL7DefSegment.hl7DefFields?.ForEach(x => x.HL7DefFieldNum=0);
				}
			}
			//A copy of one whose password was not told to this computer has none: it is entered again.
			new HL7DefEdit(hL7Def).Save(Rows.ApiLeftOut.IsNotKnown(hL7Def,nameof(hL7Def.SftpPassword)) || string.IsNullOrEmpty(hL7Def.SftpPassword) ? null : Secrets.TryDecrypt(hL7Def.SftpPassword));
			return hL7Def.HL7DefNum;
		}

		///<summary>The definition without its password, which the API never answers.</summary>
		private static JsonObject MakeBody(DbHL7Def hL7Def) {
			return new JsonObject {
				[nameof(HL7DefSave.HL7DefNum)]=SetupListsApi.Key(hL7Def.HL7DefNum),
				[nameof(HL7DefSave.Description)]=SetupListsApi.Text(hL7Def.Description),
				[nameof(HL7DefSave.ModeTx)]=SetupListsApi.Name(hL7Def.ModeTx),
				[nameof(HL7DefSave.IncomingFolder)]=SetupListsApi.Text(hL7Def.IncomingFolder),
				[nameof(HL7DefSave.OutgoingFolder)]=SetupListsApi.Text(hL7Def.OutgoingFolder),
				[nameof(HL7DefSave.IncomingPort)]=SetupListsApi.Text(hL7Def.IncomingPort),
				[nameof(HL7DefSave.OutgoingIpPort)]=SetupListsApi.Text(hL7Def.OutgoingIpPort),
				[nameof(HL7DefSave.FieldSeparator)]=SetupListsApi.Text(hL7Def.FieldSeparator),
				[nameof(HL7DefSave.ComponentSeparator)]=SetupListsApi.Text(hL7Def.ComponentSeparator),
				[nameof(HL7DefSave.SubcomponentSeparator)]=SetupListsApi.Text(hL7Def.SubcomponentSeparator),
				[nameof(HL7DefSave.RepetitionSeparator)]=SetupListsApi.Text(hL7Def.RepetitionSeparator),
				[nameof(HL7DefSave.EscapeCharacter)]=SetupListsApi.Text(hL7Def.EscapeCharacter),
				[nameof(HL7DefSave.IsInternal)]=hL7Def.IsInternal,
				[nameof(HL7DefSave.InternalType)]=SetupListsApi.Name(hL7Def.InternalType),
				[nameof(HL7DefSave.InternalTypeVersion)]=SetupListsApi.Text(hL7Def.InternalTypeVersion),
				[nameof(HL7DefSave.IsEnabled)]=hL7Def.IsEnabled,
				[nameof(HL7DefSave.Note)]=SetupListsApi.Text(hL7Def.Note),
				[nameof(HL7DefSave.HL7Server)]=SetupListsApi.Text(hL7Def.HL7Server),
				[nameof(HL7DefSave.HL7ServiceName)]=SetupListsApi.Text(hL7Def.HL7ServiceName),
				[nameof(HL7DefSave.ShowDemographics)]=SetupListsApi.Name(hL7Def.ShowDemographics),
				[nameof(HL7DefSave.ShowAppts)]=hL7Def.ShowAppts,
				[nameof(HL7DefSave.ShowAccount)]=hL7Def.ShowAccount,
				[nameof(HL7DefSave.IsQuadAsToothNum)]=hL7Def.IsQuadAsToothNum,
				[nameof(HL7DefSave.LabResultImageCat)]=SetupListsApi.Key(hL7Def.LabResultImageCat),
				[nameof(HL7DefSave.SftpUsername)]=SetupListsApi.Text(hL7Def.SftpUsername),
				[nameof(HL7DefSave.SftpInSocket)]=SetupListsApi.Text(hL7Def.SftpInSocket),
				[nameof(HL7DefSave.HasLongDCodes)]=hL7Def.HasLongDCodes,
				[nameof(HL7DefSave.IsProcApptEnforced)]=hL7Def.IsProcApptEnforced,
				[nameof(HL7DefSave.Messages)]=SetupListsApi.Rows(hL7Def.hl7DefMessages??new List<DbHL7DefMessage>(),MakeMessage),
			};
		}

		private static JsonNode MakeMessage(DbHL7DefMessage hL7DefMessage) {
			return new JsonObject {
				[nameof(HL7DefMessageSave.HL7DefMessageNum)]=SetupListsApi.Key(hL7DefMessage.HL7DefMessageNum),
				[nameof(HL7DefMessageSave.MessageType)]=SetupListsApi.Name(hL7DefMessage.MessageType),
				[nameof(HL7DefMessageSave.EventType)]=SetupListsApi.Name(hL7DefMessage.EventType),
				[nameof(HL7DefMessageSave.InOrOut)]=SetupListsApi.Name(hL7DefMessage.InOrOut),
				[nameof(HL7DefMessageSave.ItemOrder)]=hL7DefMessage.ItemOrder,
				[nameof(HL7DefMessageSave.Note)]=SetupListsApi.Text(hL7DefMessage.Note),
				[nameof(HL7DefMessageSave.MessageStructure)]=SetupListsApi.Name(hL7DefMessage.MessageStructure),
				[nameof(HL7DefMessageSave.Segments)]=SetupListsApi.Rows(hL7DefMessage.ListHL7DefSegments??new List<DbHL7DefSegment>(),MakeSegment),
			};
		}

		private static JsonNode MakeSegment(DbHL7DefSegment hL7DefSegment) {
			return new JsonObject {
				[nameof(HL7DefSegmentSave.HL7DefSegmentNum)]=SetupListsApi.Key(hL7DefSegment.HL7DefSegmentNum),
				[nameof(HL7DefSegmentSave.ItemOrder)]=hL7DefSegment.ItemOrder,
				[nameof(HL7DefSegmentSave.CanRepeat)]=hL7DefSegment.CanRepeat,
				[nameof(HL7DefSegmentSave.IsOptional)]=hL7DefSegment.IsOptional,
				[nameof(HL7DefSegmentSave.SegmentName)]=SetupListsApi.Name(hL7DefSegment.SegmentName),
				[nameof(HL7DefSegmentSave.Note)]=SetupListsApi.Text(hL7DefSegment.Note),
				[nameof(HL7DefSegmentSave.Fields)]=SetupListsApi.Rows(hL7DefSegment.hl7DefFields??new List<DbHL7DefField>(),x => new JsonObject {
					[nameof(HL7DefFieldSave.HL7DefFieldNum)]=SetupListsApi.Key(x.HL7DefFieldNum),
					[nameof(HL7DefFieldSave.OrdinalPos)]=x.OrdinalPos,
					[nameof(HL7DefFieldSave.TableId)]=SetupListsApi.Text(x.TableId),
					[nameof(HL7DefFieldSave.DataType)]=SetupListsApi.Name(x.DataType),
					[nameof(HL7DefFieldSave.FieldName)]=SetupListsApi.Text(x.FieldName),
					[nameof(HL7DefFieldSave.FixedText)]=SetupListsApi.Text(x.FixedText),
				}),
			};
		}

		///<summary>A row added in memory (when it is not there yet), and the list in its order, as the database would answer it.</summary>
		public static void PutInOrder<T>(List<T> listRows,T row,Func<T,int> funcGetOrder) where T:TableBase {
			if(!listRows.Contains(row)) {
				listRows.Add(row);
			}
			List<T> listOrdered=listRows.OrderBy(funcGetOrder).ToList();
			listRows.Clear();
			listRows.AddRange(listOrdered);
		}
	}
}
