// For the tests of deposits and accounting entries: the lists in memory as they come from the OpenPMS API, without the bank numbers of the accounts, the clinics and the practice.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>Until it is disposed: reading one of these numbers from the lists stops with its name. A list that had no rows has one meanwhile.</summary>
	public sealed class BankNumbersLeftOut:IDisposable {
		private readonly B.IRowsCache _rowsCacheAccounts=GetCache(typeof(B.Accounts),typeof(B.Account));
		private readonly B.IRowsCache _rowsCacheClinics=GetCache(typeof(B.Clinics),typeof(B.Clinic));
		private readonly List<B.TableBase>? _listAccounts;
		private readonly List<B.TableBase>? _listClinics;
		private readonly B.Pref _pref;

		public BankNumbersLeftOut() {
			_listAccounts=_rowsCacheAccounts.GetRowsKept();
			_listClinics=_rowsCacheClinics.GetRowsKept();
			_pref=B.Prefs.GetOne(B.PrefName.PracticeBankNumber);
			List<B.Account> listAccounts=_rowsCacheAccounts.GetRowsKept()?.Cast<B.Account>().ToList()??new List<B.Account>();
			if(listAccounts.Count==0) {
				listAccounts.Add(new B.Account { AccountNum=3,Description="Checking" });
			}
			listAccounts.ForEach(x => { x.BankNumber=""; LeaveOut(x,nameof(B.Account.BankNumber)); });
			_rowsCacheAccounts.FillFromRows(listAccounts.Cast<B.TableBase>().ToList());
			List<B.Clinic> listClinics=_rowsCacheClinics.GetRowsKept()?.Cast<B.Clinic>().ToList()??new List<B.Clinic>();
			if(listClinics.Count==0) {
				listClinics.Add(new B.Clinic { ClinicNum=3,Abbr="North",Description="North" });
			}
			listClinics.ForEach(x => { x.BankNumber=""; LeaveOut(x,nameof(B.Clinic.BankNumber)); });
			_rowsCacheClinics.FillFromRows(listClinics.Cast<B.TableBase>().ToList());
			B.Pref pref=new B.Pref { PrefNum=_pref.PrefNum,PrefName=_pref.PrefName,ValueString="" };
			LeaveOut(pref,nameof(B.Pref.ValueString));
			B.Prefs.UpdateValueForKey(pref);
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.PrefC.GetString(B.PrefName.PracticeBankNumber));
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.Clinics.GetDeepCopy()[0].BankNumber.ToString());
			Assert.ThrowsExactly<B.ColumnNotKnownException>(() => B.Accounts.GetDeepCopy()[0].BankNumber.ToString());
		}

		public void Dispose() {
			if(_listAccounts==null) {
				B.Accounts.ClearCache();
			}
			else {
				_rowsCacheAccounts.FillFromRows(_listAccounts);
			}
			if(_listClinics==null) {
				B.Clinics.ClearCache();
			}
			else {
				_rowsCacheClinics.FillFromRows(_listClinics);
			}
			B.Prefs.UpdateValueForKey(_pref);
		}

		internal static B.IRowsCache GetCache(Type type,Type typeRow) {
			return type.GetFields(BindingFlags.Static|BindingFlags.NonPublic).Where(x => typeof(B.IRowsCache).IsAssignableFrom(x.FieldType)).Select(x => (B.IRowsCache)x.GetValue(null)!)
				.Single(x => x.TypeRow==typeRow);
		}

		internal static void LeaveOut(B.TableBase row,string column) {
			typeof(B.TableBase).GetMethod("SetColumnsNotKnown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(row,new object[] { new[] { column } });
		}
	}
}
