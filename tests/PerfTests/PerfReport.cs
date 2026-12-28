// Puts the two records of a step together (what passed on the wire, and what the program says asked for it) and writes them as tab-separated
// files: steps.tsv has a line for each step, queries.tsv a line for each query of a step, files.tsv the image files, areas.tsv the questions
// whether an area goes to the API. The waiting of a step on a network is its round trips times the latency.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PerfTests {
	internal class PerfReport {
		private readonly string _name;
		private readonly bool _isDetailed;

		///<summary>Starts the files of a run: name goes into each file's name.</summary>
		internal PerfReport(string name,bool isDetailed) {
			_name=name;
			_isDetailed=isDetailed;
			Write("steps",false,"run","step","queries","queriesUi","distinct","sameTextAgain","perRowGroups","connects","resets","roundTrips","roundTripsUi","kbReceived","kbSent",
				"dbMs","wait0.3ms","wait3ms","wait10ms","handlerMs","settledMs","cpuMs","jitMethods","jitMs","assemblies","allocatedMB","fileReads","fileReadMB","fileWriteMB",
				"imageFileOps","imageFileMB","areaQuestions","notes");
			if(_isDetailed) {
				Write("queries",false,"run","step","no","atMs","kind","thread","turns","received","ms","callers","sql");
				Write("files",false,"run","step","action","thread","bytes","ms","path","result","callers");
				Write("areas",false,"run","step","area","thread","callers");
			}
		}

		private void Write(string file,bool isAppend,params object[] arrayValues) {
			string line=string.Join("\t",arrayValues.Select(x => Convert.ToString(x,CultureInfo.InvariantCulture)))+"\r\n";
			string path=PerfEnv.GetOutFile(_name+"-"+file+".tsv");
			if(isAppend) {
				File.AppendAllText(path,line,Encoding.UTF8);
			}
			else {
				File.WriteAllText(path,line,Encoding.UTF8);
			}
		}

		///<summary>The query with its values taken out, to find the same query asked once for each row.</summary>
		internal static string GetShape(string sql) {
			string shape=Regex.Replace(sql,"'(?:[^'\\\\]|\\\\.|'')*'","?");
			shape=Regex.Replace(shape,"\\b\\d+(?:\\.\\d+)?\\b","?");
			shape=Regex.Replace(shape,"\\(\\s*\\?(?:\\s*,\\s*\\?)*\\s*\\)","(?)");
			return Regex.Replace(shape,"\\s+"," ").Trim();
		}

		internal static string Flatten(string sql) {
			return sql.Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
		}

		private static string Get(List<string> listLines,string name) {
			return listLines.FirstOrDefault(x => x.StartsWith(name+"=",StringComparison.Ordinal))?.Substring(name.Length+1)??"";
		}

		///<summary>Milliseconds since the first command of the step.</summary>
		internal static string GetAtMs(List<WireCommand> listWire,long ticks) {
			return listWire.Count==0 ? "" : ((ticks-listWire[0].TicksStart)*1000.0/System.Diagnostics.Stopwatch.Frequency).ToString("0",CultureInfo.InvariantCulture);
		}

		///<summary>listWire is what the relay saw during the step, listLines what the program's side returned.</summary>
		internal void Add(string run,string step,List<WireCommand> listWire,List<string> listLines) {
			List<WireCommand> listQueries=listWire.Where(x => x.Kind=="Query" && x.Sql!="SET NAMES utf8mb4" && x.Sql!="SET NAMES utf8mb4;").ToList();
			//The program's activities carry the same text as the wire; the n-th of a text is the n-th on the wire.
			Dictionary<string,Queue<string[]>> dictCallers=new Dictionary<string,Queue<string[]>>();
			foreach(string line in listLines.Where(x => x.StartsWith("db\tExecute",StringComparison.Ordinal))) {
				string[] arrayFields=line.Split(new[] { '\t' },6);
				string key=Flatten(arrayFields[5]).Trim();
				if(!dictCallers.ContainsKey(key)) {
					dictCallers[key]=new Queue<string[]>();
				}
				dictCallers[key].Enqueue(arrayFields);
			}
			int countUi=0;
			int turnsUi=0;
			int no=0;
			foreach(WireCommand wireCommand in listWire) {
				string[] arrayFields=null;
				string key=Flatten(wireCommand.Sql).Trim();
				if(wireCommand.Kind=="Query" && dictCallers.TryGetValue(key,out Queue<string[]> queue) && queue.Count>0) {
					arrayFields=queue.Dequeue();
				}
				if(arrayFields!=null && arrayFields[2]=="ui") {
					countUi++;
					turnsUi+=wireCommand.Turns;
				}
				if(_isDetailed) {
					Write("queries",true,run,step,++no,GetAtMs(listWire,wireCommand.TicksStart),wireCommand.Kind,arrayFields?[2]??"",wireCommand.Turns,wireCommand.BytesReceived,
						wireCommand.Ms.ToString("0.00",CultureInfo.InvariantCulture),arrayFields?[4]??"",key.Length>1500 ? key.Substring(0,1500)+"..." : key);
				}
			}
			//A reset before a query of the window's thread waits on that thread too; the relay cannot tell whose it is, so the share is taken.
			int countResets=listWire.Count(x => x.Kind=="Reset");
			int turnsResets=listWire.Where(x => x.Kind=="Reset").Sum(x => x.Turns);
			if(listQueries.Count>0) {
				turnsUi+=(int)Math.Round((double)turnsResets*countUi/listQueries.Count);
			}
			List<string> listShapes=listQueries.Select(x => GetShape(x.Sql)).ToList();
			int turns=listWire.Sum(x => x.Turns);
			List<string[]> listFiles=listLines.Where(x => x.StartsWith("file\t",StringComparison.Ordinal)).Select(x => x.Split('\t')).ToList();
			List<string> listAreas=listLines.Where(x => x.StartsWith("api\t",StringComparison.Ordinal)).ToList();
			if(_isDetailed) {
				foreach(string[] arrayFields in listFiles) {
					Write("files",true,new object[] { run,step }.Concat(arrayFields.Skip(1)).ToArray());
				}
				foreach(string line in listAreas) {
					Write("areas",true,new object[] { run,step }.Concat(line.Split('\t').Skip(1)).ToArray());
				}
			}
			Write("steps",true,run,step,listQueries.Count,countUi,listQueries.Select(x => x.Sql).Distinct().Count(),listQueries.Count-listQueries.Select(x => x.Sql).Distinct().Count(),
				listShapes.GroupBy(x => x).Count(x => x.Count()>=4),listWire.Count(x => x.Kind=="Connect"),countResets,turns,turnsUi,
				(listWire.Sum(x => x.BytesReceived)/1024.0).ToString("0",CultureInfo.InvariantCulture),(listWire.Sum(x => x.BytesSent)/1024.0).ToString("0",CultureInfo.InvariantCulture),
				listWire.Sum(x => x.Ms).ToString("0",CultureInfo.InvariantCulture),(turns*0.3).ToString("0",CultureInfo.InvariantCulture),turns*3,turns*10,
				Get(listLines,"handlerMs"),Get(listLines,"settledMs"),Get(listLines,"cpuMs"),Get(listLines,"jitMethods"),Get(listLines,"jitMs"),Get(listLines,"assemblies"),
				Get(listLines,"allocatedMB"),Get(listLines,"fileReads"),Get(listLines,"fileReadMB"),Get(listLines,"fileWriteMB"),listFiles.Count,
				(listFiles.Sum(x => Math.Max(0,long.Parse(x[3],CultureInfo.InvariantCulture)))/1048576.0).ToString("0.0",CultureInfo.InvariantCulture),listAreas.Count,
				string.Join("; ",listLines.Where(x => x.StartsWith("exception\t",StringComparison.Ordinal) || x.StartsWith("window\t",StringComparison.Ordinal)
					|| x.StartsWith("error\t",StringComparison.Ordinal))).Replace('\t',' '));
		}
	}
}
