using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>The earlier versions of commlogs. The server keeps one with each change of an entry, in a table of its own: the practice's database has none, so only listCommlogHists is asked.</summary>
	public class CommlogHists {
		///<summary>The newest first.</summary>
		public static List<CommlogHist> GetAllForCommlog(long commlogNum) {
			if(commlogNum==0) {
				return new List<CommlogHist>();
			}
			return Api.Rows.ApiRows.List(new Api.Rows.CommlogHistFilter { CommlogNum=commlogNum }).OrderByDescending(x => GetChanged(x)).ThenByDescending(x => x.CommlogHistNum).ToList();
		}

		///<summary>When the entry was changed, and this version of it kept.</summary>
		public static DateTime GetChanged(CommlogHist commlogHist) {
			return commlogHist.DateTEntry.Year<1880 ? commlogHist.DateTStamp : commlogHist.DateTEntry;//the specification lets it be null
		}
	}
}
