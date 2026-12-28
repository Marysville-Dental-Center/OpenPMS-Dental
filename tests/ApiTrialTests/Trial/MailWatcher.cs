// Reads what an action sent, beside DatabaseWatcher and FileWatcher: the stand-in's folder has two files for each message, the message as it came over the wire (.eml) and who it was for and
// what became of it (.json). One that was refused has only the second.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ApiTrialTests {
	///<summary>One message, or the try to send one.</summary>
	public sealed class MailFound {
		///<summary>The name of its files, without the ending.</summary>
		public string Name { get; }
		///<summary>What it says, by what it is about ("Header.Subject", "Part 1.Text"); see MailText.</summary>
		public IReadOnlyDictionary<string,string> Texts { get; }

		public MailFound(string name,IReadOnlyDictionary<string,string> texts) {
			Name=name;
			Texts=texts;
		}

		public override string ToString() {
			return string.Join("; ",Texts.Where(x => x.Key.StartsWith(MailText.DELIVERY,StringComparison.Ordinal) || x.Key==MailText.HEADER+"Subject").Select(x => x.Key+": "+x.Value));
		}
	}

	public sealed class MailWatcher {
		private const string MESSAGE=".eml";
		private const string DELIVERY=".json";
		///<summary>So long nothing may have changed: the stand-in writes the second file after the first, and after the connection of the sender has ended.</summary>
		private static readonly TimeSpan _timeSpanQuiet=TimeSpan.FromMilliseconds(400);
		private static readonly TimeSpan _timeSpanLimit=TimeSpan.FromSeconds(20);
		private readonly string _folder;
		private HashSet<string> _hashSetSeen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		public MailWatcher(string folder) {
			_folder=folder;
			ReadAgain();
		}

		///<summary>After a reset: what is there now is no action's.</summary>
		public void ReadAgain() {
			_hashSetSeen=new HashSet<string>(WaitForNames(),StringComparer.OrdinalIgnoreCase);
		}

		///<summary>What came since the last time, in its order.</summary>
		public List<MailFound> ReadNew() {
			List<MailFound> listFound=new List<MailFound>();
			foreach(string name in WaitForNames().Where(_hashSetSeen.Add)) {
				string pathMessage=Path.Combine(_folder,name+MESSAGE);
				listFound.Add(new MailFound(name,MailText.Read(File.Exists(pathMessage) ? File.ReadAllBytes(pathMessage) : null,File.ReadAllText(Path.Combine(_folder,name+DELIVERY)))));
			}
			return listFound;
		}

		///<summary>When every message has its second file and nothing is being written any more.</summary>
		private List<string> WaitForNames() {
			DateTime dateTimeLimit=DateTime.UtcNow+_timeSpanLimit;
			string before="";
			while(true) {
				FileInfo[] arrayFiles=new DirectoryInfo(_folder).GetFiles();
				string now=string.Join("|",arrayFiles.OrderBy(x => x.Name,StringComparer.Ordinal).Select(x => x.Name+" "+x.Length));
				List<string> listNames=arrayFiles.Where(x => x.Extension==DELIVERY).Select(x => Path.GetFileNameWithoutExtension(x.Name)).OrderBy(x => x,StringComparer.Ordinal).ToList();
				List<string> listAlone=arrayFiles.Where(x => x.Extension==MESSAGE).Select(x => Path.GetFileNameWithoutExtension(x.Name)).Except(listNames).ToList();
				if(now==before && listAlone.Count==0) {
					return listNames;
				}
				if(DateTime.UtcNow>dateTimeLimit) {
					throw new TimeoutException("The stand-in for mail has not ended writing: "+string.Join(", ",listAlone));
				}
				before=now;
				Thread.Sleep(_timeSpanQuiet);
			}
		}
	}
}
