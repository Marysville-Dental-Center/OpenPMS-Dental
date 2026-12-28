#nullable enable
// What X835 reads of the messages in a folder (EraReading) is what is stored beside them as JSON. The folder is not in this repository: the environment variable
// OPMS_ERA_READING_FOLDER names it, and without it these tests are skipped. Only synthetic messages belong in it (docs/port-notes/READS-DEPOSITS.md, R1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BERATests {
	[TestClass]
	public class EraReadingTests {
		///<summary>Set to 1 to write the .json files anew. 01-plain.json is written by hand from the rules and is never written here.</summary>
		private const string ENV_WRITE="OPMS_WRITE_ERA_READING";
		private const string ENV_FOLDER="OPMS_ERA_READING_FOLDER";
		private const string EXAMPLE="01-plain";

		private static string Folder => Environment.GetEnvironmentVariable(ENV_FOLDER)??"";

		private static List<string> GetNames(string pattern) {
			return Directory.GetFiles(Folder,pattern).Select(x => Path.GetFileNameWithoutExtension(x)).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		[TestInitialize]
		public void SkipWithoutFolder() {
			if(Folder=="") {
				Assert.Inconclusive(ENV_FOLDER+" is not set.");
			}
		}

		[TestMethod]
		public void WhatX835Reads_IsWhatIsStored() {
			bool isWriting=Environment.GetEnvironmentVariable(ENV_WRITE)=="1";
			List<string> listNames=GetNames("*.835");
			Assert.IsTrue(listNames.Count>0,"No message in the folder.");
			List<string> listDifferences=new List<string>();
			foreach(string name in listNames) {
				JsonObject jsonRead=EraReading.Read(File.ReadAllText(Path.Combine(Folder,name+".835")));
				string path=Path.Combine(Folder,name+".json");
				if(isWriting && name!=EXAMPLE) {
					File.WriteAllText(path,EraReading.ToText(jsonRead),new UTF8Encoding(false));
				}
				if(!File.Exists(path)) {
					listDifferences.Add(name+": no .json");
					continue;
				}
				Compare(name+":",JsonNode.Parse(File.ReadAllText(path)),jsonRead,listDifferences);
			}
			Assert.AreEqual("",string.Join(Environment.NewLine,listDifferences.Take(40)),"Written anew with "+ENV_WRITE+"=1.");
			CollectionAssert.AreEqual(listNames,GetNames("*.json"));
		}

		///<summary>Each element of the messages is in a field or in NotRead: one that is changed changes the form. Not so the first of a segment that is known by it (N1, DTM, CAS).</summary>
		[TestMethod]
		public void EveryElement_IsInAFieldOrInNotRead() {
			List<string> listLost=new List<string>();
			foreach(string name in GetNames("*.835")) {
				listLost.AddRange(GetLost(File.ReadAllText(Path.Combine(Folder,name+".835")).Replace("\r","").Replace("\n","")).Select(x => name+": "+x));
			}
			Assert.AreEqual("",string.Join(Environment.NewLine,listLost));
		}

		private static List<string> GetLost(string message) {
			List<string> listLost=new List<string>();
			if(!message.StartsWith("ISA",StringComparison.Ordinal)) {
				return listLost;
			}
			char separatorElement=message[3],separatorPart=message[104],separatorSegment=message[105];
			string[] arrayEnvelope=new[] { "ISA","GS","ST","SE","GE","IEA","TA1","" };
			List<string[]> listSegments=message.Split(separatorSegment).Select(x => x.Split(separatorElement)).ToList();
			string before=EraReading.Read(message).ToJsonString();
			if(before.Contains("\"IsRefused\":true",StringComparison.Ordinal)) {
				return listLost;
			}
			foreach(string[] arrayElements in listSegments.Where(x => !arrayEnvelope.Contains(x[0]))) {
				for(int i=arrayElements[0]=="N1" || arrayElements[0]=="DTM" || arrayElements[0]=="CAS" ? 2 : 1;i<arrayElements.Length;i++) {
					string element=arrayElements[i];
					if(arrayElements[0]=="BPR" && i==3 && element!="C") {
						continue;//whatever is not C is no credit
					}
					string[] arrayParts=element.Split(separatorPart);
					for(int j=0;j<arrayParts.Length;j++) {
						if(arrayParts[j]=="") {
							continue;
						}
						string part=arrayParts[j];
						arrayParts[j]=part+"7";
						arrayElements[i]=string.Join(separatorPart,arrayParts);
						string after;
						try {
							after=EraReading.Read(string.Join(separatorSegment,listSegments.Select(x => string.Join(separatorElement,x)))).ToJsonString();
						}
						finally {
							arrayParts[j]=part;
							arrayElements[i]=element;
						}
						if(after==before) {
							listLost.Add(arrayElements[0]+i.ToString("00")+": "+element);
						}
					}
				}
			}
			return listLost.Distinct().ToList();
		}

		private static void Compare(string path,JsonNode? jsonExpected,JsonNode? jsonActual,List<string> listDifferences) {
			if(jsonExpected is JsonObject objectExpected && jsonActual is JsonObject objectActual) {
				foreach(string field in objectExpected.Select(x => x.Key).Union(objectActual.Select(x => x.Key))) {
					if(!objectExpected.ContainsKey(field) || !objectActual.ContainsKey(field)) {
						listDifferences.Add(path+" "+field+" is only in "+(objectActual.ContainsKey(field) ? "what is read" : "the file"));
						continue;
					}
					Compare(path+(path.EndsWith(":",StringComparison.Ordinal) ? " " : ".")+field,objectExpected[field],objectActual[field],listDifferences);
				}
				return;
			}
			if(jsonExpected is JsonArray arrayExpected && jsonActual is JsonArray arrayActual) {
				if(arrayExpected.Count!=arrayActual.Count) {
					listDifferences.Add(path+" has "+arrayExpected.Count+" entries in the file and "+arrayActual.Count+" read");
				}
				for(int i=0;i<Math.Min(arrayExpected.Count,arrayActual.Count);i++) {
					Compare(path+"["+i+"]",arrayExpected[i],arrayActual[i],listDifferences);
				}
				return;
			}
			if(!JsonNode.DeepEquals(jsonExpected,jsonActual)) {
				listDifferences.Add(path+" is "+(jsonExpected?.ToJsonString()??"null")+" in the file and "+(jsonActual?.ToJsonString()??"null")+" read");
			}
		}
	}
}
