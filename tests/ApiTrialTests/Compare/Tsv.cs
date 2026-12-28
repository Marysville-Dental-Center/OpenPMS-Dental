// The harness's lists: tab-separated, '#' starts a comment line, and every row has all its columns.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace ApiTrialTests {
	public static class Tsv {
		public static List<string[]> Read(string path,int countColumns) {
			List<string[]> listRows=new List<string[]>();
			string[] arrayLines=File.ReadAllLines(path);
			for(int i=0;i<arrayLines.Length;i++) {
				if(arrayLines[i]=="" || arrayLines[i][0]=='#') {
					continue;
				}
				string[] arrayFields=arrayLines[i].Split('\t');
				if(arrayFields.Length!=countColumns) {
					throw new FormatException(Path.GetFileName(path)+", line "+(i+1)+": "+arrayFields.Length+" columns, not "+countColumns+".");
				}
				listRows.Add(arrayFields);
			}
			return listRows;
		}
	}
}
