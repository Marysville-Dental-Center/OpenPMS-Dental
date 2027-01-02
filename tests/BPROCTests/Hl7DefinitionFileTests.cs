// docs/specs/hl7/built-in-definitions.tsv: the HL7 definitions that exist only in the program's code (OpenPmsDentalBusiness/HL7/Internal*.cs, MedLabv2_3.cs), as the OpenPMS API has them (docs/specs/api-hl7.md,
// section 4.1). The API's side makes the file from that code; here it is held against what the code builds.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;

namespace BPROCTests {
	[TestClass]
	public class Hl7DefinitionFileTests {
		///<summary>In place of a fixed text that is the definition's own description, as the practice stored it.</summary>
		private const string DESCRIPTION="@Description";

		///<summary>What a definition starts with when it is enabled, in the file's order; the practice can change each of them afterwards.</summary>
		private static readonly string[] _arrayHeads={ nameof(HL7Def.ModeTx),nameof(HL7Def.FieldSeparator),nameof(HL7Def.ComponentSeparator),nameof(HL7Def.SubcomponentSeparator),nameof(HL7Def.RepetitionSeparator),
			nameof(HL7Def.EscapeCharacter),nameof(HL7Def.ShowDemographics),nameof(HL7Def.ShowAppts),nameof(HL7Def.ShowAccount),nameof(HL7Def.IsQuadAsToothNum),nameof(HL7Def.HasLongDCodes),nameof(HL7Def.IsProcApptEnforced) };

		[TestMethod]
		public void File_IsWhatTheProgramBuilds() {
			string[] arrayStored=File.ReadAllLines(ForkMigrationTests.TestDb.FindRepoFile(Path.Combine("docs","specs","hl7","built-in-definitions.tsv"))).Where(x => !x.StartsWith('#')).ToArray();
			List<string> listBuilt=Enum.GetValues<HL7InternalType>().SelectMany(MakeRows).ToList();
			List<string> listDifferences=Enumerable.Range(0,Math.Max(arrayStored.Length,listBuilt.Count)).Where(x => arrayStored.ElementAtOrDefault(x)!=listBuilt.ElementAtOrDefault(x))
				.Select(x => "row "+(x+1)+": the file has \""+arrayStored.ElementAtOrDefault(x)+"\", the program \""+listBuilt.ElementAtOrDefault(x)+"\"").ToList();
			Assert.AreEqual(0,listDifferences.Count,"The API's side has this file: when a definition changes, they make it anew.\r\n"+string.Join("\r\n",listDifferences.Take(20)));
		}

		///<summary>What the file has no place for: were one of these used, it would say too little. A field's table number isn't in it either: HL7 Defs shows it, and no message is read or written by it.</summary>
		[TestMethod]
		public void File_LeavesNothingOut() {
			foreach(HL7InternalType hL7InternalType in Enum.GetValues<HL7InternalType>()) {
				HL7Def hL7DefNew=Make(hL7InternalType,null);
				Assert.AreEqual((true,false,"",0L),(hL7DefNew.IsInternal,hL7DefNew.IsEnabled,hL7DefNew.Note,hL7DefNew.LabResultImageCat),hL7InternalType.ToString());
				foreach(string value in new[] { hL7DefNew.IncomingFolder,hL7DefNew.OutgoingFolder,hL7DefNew.IncomingPort,hL7DefNew.OutgoingIpPort,hL7DefNew.SftpInSocket,hL7DefNew.SftpUsername }) {
					Assert.AreEqual("",value,hL7InternalType.ToString());
				}
				foreach(HL7DefMessage hL7DefMessage in hL7DefNew.hl7DefMessages) {
					string place=hL7InternalType+" "+hL7DefMessage.MessageType+" ";
					Assert.AreEqual("",hL7DefMessage.Note??"",place);
					Assert.AreEqual(default(EventTypeHL7),hL7DefMessage.EventType,place);
					foreach(HL7DefSegment hL7DefSegment in hL7DefMessage.ListHL7DefSegments) {
						Assert.AreEqual("",hL7DefSegment.Note??"",place+hL7DefSegment.SegmentName);
						foreach(HL7DefField hL7DefField in hL7DefSegment.hl7DefFields) {
							Assert.AreNotEqual(string.IsNullOrEmpty(hL7DefField.FieldName),string.IsNullOrEmpty(hL7DefField.FixedText),place+hL7DefSegment.SegmentName+"."+hL7DefField.OrdinalPos+": a name or a text, not both");
							if(!string.IsNullOrEmpty(hL7DefField.FieldName)) {
								Assert.AreEqual(FieldNameAndType.GetTypeFromName(hL7DefField.FieldName),hL7DefField.DataType,place+hL7DefField.FieldName);
							}
						}
					}
				}
			}
		}

		///<summary>The rows of one definition. It is built twice, the second time as one that a practice stored with another description, to see which text follows it.</summary>
		private static List<string> MakeRows(HL7InternalType hL7InternalType) {
			HL7Def hL7Def=Make(hL7InternalType,null);
			List<string> listRows=new List<string> { Row("D",hL7InternalType,hL7Def.Description) };
			foreach(string column in _arrayHeads) {
				object value=typeof(HL7Def).GetField(column)!.GetValue(hL7Def)!;
				listRows.Add(Row("H",column,value is bool isYes ? (isYes ? 1 : 0) : value));
			}
			HL7Def hL7DefRenamed=Make(hL7InternalType,null);
			hL7DefRenamed.Description="Another description";
			hL7DefRenamed=Make(hL7InternalType,hL7DefRenamed);
			for(int i=0;i<hL7Def.hl7DefMessages.Count;i++) {
				HL7DefMessage hL7DefMessage=hL7Def.hl7DefMessages[i];
				listRows.Add(Row("M",hL7DefMessage.MessageType,hL7DefMessage.MessageStructure,hL7DefMessage.InOrOut,hL7DefMessage.ItemOrder));
				for(int j=0;j<hL7DefMessage.ListHL7DefSegments.Count;j++) {
					HL7DefSegment hL7DefSegment=hL7DefMessage.ListHL7DefSegments[j];
					listRows.Add(Row("S",hL7DefSegment.SegmentName,hL7DefSegment.ItemOrder,hL7DefSegment.CanRepeat ? 1 : 0,hL7DefSegment.IsOptional ? 1 : 0));
					for(int k=0;k<hL7DefSegment.hl7DefFields.Count;k++) {
						HL7DefField hL7DefField=hL7DefSegment.hl7DefFields[k];
						if(!string.IsNullOrEmpty(hL7DefField.FieldName)) {
							listRows.Add(Row("F",hL7DefField.OrdinalPos,hL7DefField.FieldName));
							continue;
						}
						bool isDescription=hL7DefField.FixedText!=hL7DefRenamed.hl7DefMessages[i].ListHL7DefSegments[j].hl7DefFields[k].FixedText;
						listRows.Add(Row("X",hL7DefField.OrdinalPos,isDescription ? DESCRIPTION : hL7DefField.FixedText));
					}
				}
			}
			return listRows;
		}

		private static string Row(params object[] arrayValues) {
			return string.Join("\t",arrayValues);
		}

		private static HL7Def Make(HL7InternalType hL7InternalType,HL7Def? hL7Def) {
			switch(hL7InternalType) {
				case HL7InternalType.eCWFull:
					return InternalEcwFull.GetDeepInternal(hL7Def);
				case HL7InternalType.eCWStandalone:
					return InternalEcwStandalone.GetDeepInternal(hL7Def);
				case HL7InternalType.eCWTight:
					return InternalEcwTight.GetDeepInternal(hL7Def);
				case HL7InternalType.Centricity:
					return InternalCentricity.GetDeepInternal(hL7Def);
				case HL7InternalType.HL7v2_6:
					return InternalHL7v2_6.GetDeepInternal(hL7Def);
				case HL7InternalType.MedLabv2_3:
					return MedLabv2_3.GetDeepInternal(hL7Def);
				default:
					throw new ArgumentOutOfRangeException(nameof(hL7InternalType),hL7InternalType,"A built-in definition that the file does not know.");
			}
		}
	}
}
