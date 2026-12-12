/*
 * Chức năng: QUẢN LÝ THÔNG BÁO
 * Phiên bản: 1.0
 * Ngày tạo: 28/05/2020		Người tạo: Nguyễn Văn Đồng
 * -----------------------------------------------------
 * Ngày sửa: 05/06/2020		Người sửa: Nguyễn Văn Đồng
 * Nội dung: Tạm thời bỏ đọc thông báo và link công việc
 * -----------------------------------------------------
 * Ngày sửa: 16/06/2020		Người sửa: Nguyễn Văn Đồng
 * Nội dung: Bổ sung action hành động IT360-174267
 * -----------------------------------------------------
 */

function NotifyOracle() {
	var _self = this;
	this._formOpt = {
			"_cboUser": "cboUSER_ID",
			"_cboOrg": "cboORG_ID",
            "notifyBar": "listNotify",
            "notifyNumber": "notifyNumber",
            "sqlNotifyToday": "ADM023_S01_01",
            "sqlNotifyPastday": "ADM023_S02_01",
            "sqlNotifyCount": "ADM023_S03_01",
            "sqlReadNotify": "ADM023_U04",
            "sqlNotifyAll": "ADM023_S05",
            "sqlDelNotify": "ADM023_D06",
            "sqlReadLstNotify": "ADM023_U07",
            "sqlCboUser": "ADM023_S08",
            "sqlCboOrg": "ADM023_S09",
            "sqlSynsNotify": "ADM023_I10",
            "sqlDelNotifyF": "ADM023_U11",
        };
	var mapState = { // Action tin nhắn
		    '1': 'olap/FNC002&mode=input&obj_type=', //Giao báo cáo
		    '50': 'olap/FNC002&mode=input&obj_type=', //Nhập liệu nhắc việc
		    '2': 'olap/FNC010&mode=snd', //Trình lãnh đạo
		    '51': 'olap/FNC010&mode=stt', //Trình lãnh đạo nhắc việc
		    '3': 'olap/FNC010&mode=apr', //Gửi báo cáo
		    '4': 'olap/FNC010&mode=stt', //Duyệt báo cáo cấp đơn vị giao
		    '5': 'olap/FNC010&mode=stt', //Bị từ chối cấp đơn vị giao
		    '6': 'olap/FNC002&mode=input&obj_type=', //Gửi yêu cầu đính chính
		    '7': 'olap/FNC002&mode=input&obj_type=', //Đang nhập liệu/tổng hợp
		    '8': 'olap/FNC002&mode=input&obj_type=', //Bị từ chối gửi báo cáo
		    '9': 'search/SRC001', //Duyệt báo cáo cấp đơn vị
		    //'10': 'search/SRC001', //Chưa được định nghĩa
		    '11': 'olap/FNC002&mode=input&obj_type=', //Duyệt yêu cầu đính chính
		    '12': 'olap/FNC002&mode=input&obj_type=', //Hủy giao
		    '13': 'search/SRC001', //Sửa ngày kết thúc
		    };
	
	this.load = doLoad;
	this.loadNotify = doLoadNotify;
	
	function doLoad() {
		$.i18n().locale = (typeof lang !== "undefined") ? lang : "vn";
		_initControl();
		_bindEvent();
	}
	
	function _initControl() {
        $('#txtINPUT_FR').datepicker({
          maxDate: new Date(),
          defaultDate: new Date(),
          changeYear: true,
          dateFormat: 'dd/mm/yy'
      });
      $('#txtINPUT_TO').datepicker({
    	  maxDate: new Date(),
          defaultDate: new Date(),
          changeYear: true,
          dateFormat: 'dd/mm/yy'
      });
      
	    var _opt = _self._formOpt;
		var _sql_par = [{ "name": "[0]", "value": org_id }, { "name": "[1]", "value":  tenant_id},{ "name": "[2]", "value": tenant_id }, { "name": "[3]", "value":  user_id},{ "name": "[4]", "value": tenant_id }, { "name": "[5]", "value":  user_id}];
        ComboUtil.getComboTag(_opt._cboUser, _opt.sqlCboUser, _sql_par, "", {value: '-1', text: 'Chọn người gửi'}, "sql", '', false);
        ComboUtil.getComboTag(_opt._cboOrg, _opt.sqlCboOrg, _sql_par, "", {value: '-1',text: 'Chọn đơn vị'}, "sql", '', false);
      
		loadGrid();
	}
	
	function _bindEvent() {
		 var _opt = _self._formOpt;
		 
	      $('#' + _opt._cboUser).change(function(){
	    	  loadGrid();
	      });
	      
		  $('input[type="radio"]').on('change', function(e) {
			 loadGrid();
		  });
	      
	      $('#' + _opt._cboOrg).change(function(){
	    	  loadGrid();
	      });
	      
	      $('#txtINPUT_TO').change(function(){
	    	  loadGrid();
	      });
	      
	      $('#txtINPUT_FR').change(function(){
	    	  loadGrid();
	      });
	      
	}
	
	function loadGrid() {
		var _opt = _self._formOpt;
		var obj = new Object();
		FormUtil.setFormToObject('divFilter', "", obj);
		console.log(obj);
		
        if (obj.INPUT_FR && obj.INPUT_TO && $("#txtINPUT_FR").datepicker("getDate")>  $("#txtINPUT_TO").datepicker("getDate")) {
        	DlgUtil.showMsg("Ngày bắt đầu không được lớn hơn ngày kết thúc!");
            return;
        }
        
        if (!obj.INPUT_FR) {
        	obj.INPUT_FR = "01/01/1990";
        }
        
        if (!obj.INPUT_TO) {
        	obj.INPUT_TO = moment(new Date()).format('DD/MM/YYYY');
        }
        obj.READ = $("input:radio[name=READ_TYPE]:checked").val();
		
		var _sql_par = RSUtil.buildParam("",[org_id, tenant_id,user_id, obj.USER_ID, obj.USER_ID, obj.ORG_ID, obj.ORG_ID, obj.INPUT_FR, obj.INPUT_TO, user_id, obj.READ, obj.READ, tenant_id, user_id, tenant_id, user_id]);
		var lstNotify = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlNotifyAll,_sql_par));
		console.log(lstNotify);
		
        $('#tableNotify').bootstrapTable('destroy').bootstrapTable({
            escape:false,
            columns: [{
		          checkbox: true,
		          align: 'center',
		          valign: 'middle'
		        },
		        {
					field: '',
					title: 'Chọn tất cả <a href="#" class="link underline a-right" id="btnRead">Đánh dấu đã đọc</a>',
					class: 'th-center',
					align: 'left',
					formatter: _self.formatterMsg
				},
				{
					field: '',
					title: '<a href="#" class="link" id="btnDel"><span class="fa fa-trash"></span></a>',
					class: 'th-del',
					align: 'left',
					formatter: _self.formatterAction
					}],
					 pageSize: 25,
            data: lstNotify
        });
        $(".do-nicescroll").getNiceScroll().resize();
        
		$('#btnRead').on("click", function(e) {	
			
			let selectedRow =$('#tableNotify').bootstrapTable('getSelections');
			if (selectedRow.length == 0) {
				alertify.error("Chưa có thông nào được chọn!");
				return;
			}
			
			var _msgStr= _self.convertListMsgToString(selectedRow);
			_self.readNotify(_msgStr);
		});
		
		$('#btnDel').on("click", function(e) {
			
			let selectedRow =$('#tableNotify').bootstrapTable('getSelections');
			if (selectedRow.length == 0) {
				alertify.error("Chưa có thông nào được chọn!");
				return;
			}
			
			var _msgStr= _self.convertListMsgToString(selectedRow);
			
        	DlgUtil.showConfirm("Bạn có muốn xóa những thông báo được chọn ?", function (flag) {
        		e.stopImmediatePropagation();
                if (flag) {
                	_self.delNotify(_msgStr);
                }
            });
		});
	}
	
	this.formatterMsg = function (value, row, index) {
		var _noti = '';
		if (row.MSG_STATUS == '1') {
			_noti += '<div class="bold">';
			_noti += '<span class="dot"></span>';
		} else {
			_noti += '<div>';
			_noti += '<span class="dot bg-none"></span>';
		}


		//format nhắc việc
		if(row.ACTION == '50' || row.ACTION == '51') {
			_noti += 'Báo cáo ';
			_noti += '<span class="underline"> '+ FormUtil.escape(row.OBJ_NAME) +'</span>';
			_noti += ' kỳ dữ liệu ' + row.TIME_NAME;
			_noti += ' được ';
			_noti += '<span class="underline">'+ row.ORG_NAME +'</span>';
			_noti += ' yêu cầu thực hiện báo cáo sắp hết hạn ';
			_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead(' +row.MSG_ID +', ' +row.ACTION +', ' +row.OBJ_TYPE +', ' +row.USERGROUP_ROLE+', ' +row.OBJ_ID+', ' +row.INPUT_GRANT_ID+', ' +row.STATE_ID +')"> Xem</a>';
			_noti += '</div>';
		}
		else {
			_noti += 'Báo cáo ';
			_noti += '<span class="underline"> '+ FormUtil.escape(row.OBJ_NAME) +'</span>';
			_noti += ' '+ row.ACTION_NAME;
			_noti += ' bởi <span class="underline">'+ row.ORG_NAME +'</span>';
			_noti += ' vào lúc '+ row.SND_HOUR + ' ngày '+ row.SND_DT + '. ';
			_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead(' +row.MSG_ID +', ' +row.ACTION +', ' +row.OBJ_TYPE +', ' +row.USERGROUP_ROLE+', ' +row.OBJ_ID+', ' +row.INPUT_GRANT_ID+', ' +row.STATE_ID +')"> Xem</a>';
			_noti += '</div>';
		}


		
		return [
			_noti,
		].join('');
	};
	
	this.formatterAction = function (value, row, index) {
		return [
			'<a href="#" class="link" onclick="adm023.delSingleNotify(' +row.MSG_ID +')"><span class="fa fa-trash"></span></a>',
		].join('');
	};
	
	function doLoadNotify() {
		var _opt = _self._formOpt;
		//Sync notify
    	var _par_sync = [];
    	_par_sync.push(
			{"type":"[I]","value": user_id},
			{"type":"[I]","value": tenant_id},
			{"type":"[I]","value": org_id},
			{"type":"[I]","value": tenant_id},
			{"type":"[I]","value": user_id}
			);
		
		var ret2 = jsonrpc.AjaxJson.executeSQL(_opt.sqlSynsNotify,_par_sync);
		
		var _sql_par = [{ "name": "[0]", "value": org_id }, 
			{ "name": "[1]", "value":  tenant_id}, 
			{ "name": "[2]", "value":  user_id}, 
			{ "name": "[3]", "value":  tenant_id}, 
			{ "name": "[4]", "value":  user_id}, 
			{ "name": "[5]", "value":  tenant_id}, 
			{ "name": "[6]", "value":  user_id}];
		var lstToday = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlNotifyToday,_sql_par));

		var _sql_par1 = [
			{ "name": "[0]", "value":  tenant_id},
			{ "name": "[1]", "value": org_id },
			{ "name": "[2]", "value":  tenant_id},
			{ "name": "[3]", "value":  user_id},
			{ "name": "[4]", "value":  tenant_id},
			{ "name": "[5]", "value":  user_id},
			{ "name": "[6]", "value":  tenant_id},
			{ "name": "[7]", "value":  user_id}];

		var lstPast = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlNotifyPastday,_sql_par1));
		//alert(JSON.stringify(lstPast))
		var notiCount = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlNotifyCount,[{ "name": "[0]", "value":  tenant_id},
																								{ "name": "[1]", "value":  org_id},
																								{ "name": "[2]", "value":  user_id},
																								{ "name": "[3]", "value":  tenant_id},
																								{ "name": "[4]", "value":  user_id},
																								{ "name": "[5]", "value":  tenant_id},
																								{ "name": "[6]", "value":  user_id}]));
		
		
		//Set noti number
		$('#' + _opt.notifyNumber).html(notiCount[0].READ_CNT);
		if (notiCount[0].READ_CNT > 0) {
			$('#' + _opt.notifyNumber).show();
		} else {
			$('#' + _opt.notifyNumber).hide();
		}
		
		var _noti = '';
		_noti += '<div class="item title">Hôm nay</div>';
		if (lstToday.length > 0) {
			for (var i =0; i < lstToday.length; i++) {
				_noti += '<div class="item">';
				if (lstToday[i].MSG_STATUS == '1') {
					_noti += '<span class="dot"></span>';
				} else {
					_noti += '<span class="dot bg-none"></span>';
				}

				//format thông báo nhắc việc
				if (lstToday[i].ACTION == '50' || lstToday[i].ACTION == '51') {
					_noti += 'Báo cáo ';
					_noti += '<span class="underline"> '+ FormUtil.escape(lstToday[i].OBJ_NAME) +'</span>';
					_noti += ' kỳ dữ liệu ' + lstToday[i].TIME_NAME;
					_noti += ' được ';
					_noti += '<span class="underline">'+ lstToday[i].ORG_NAME +'</span>';
					_noti += ' yêu cầu thực hiện báo cáo sắp hết hạn ';
					_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead('+ lstToday[i].MSG_ID +', ' +lstToday[i].ACTION +', ' +lstToday[i].OBJ_TYPE + ', ' + lstToday[i].USERGROUP_ROLE+', ' +lstToday[i].OBJ_ID +', ' +lstToday[i].INPUT_GRANT_ID+', ' +lstToday[i].STATE_ID+')"> Xem</a>';
					_noti += '</div>';
				}
				else {
					_noti += 'Báo cáo ';
					_noti += '<span class="underline"> '+ FormUtil.escape(lstToday[i].OBJ_NAME) +'</span>';
					_noti += ' '+ lstToday[i].ACTION_NAME;
					_noti += ' bởi <span class="underline">'+ lstToday[i].ORG_NAME +'</span>';
					_noti += ' vào lúc '+ lstToday[i].SND_HOUR + ' ngày '+ lstToday[i].SND_DT + '. ';
					_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead('+ lstToday[i].MSG_ID +', ' +lstToday[i].ACTION +', ' +lstToday[i].OBJ_TYPE + ', ' + lstToday[i].USERGROUP_ROLE+', ' +lstToday[i].OBJ_ID +', ' +lstToday[i].INPUT_GRANT_ID+', ' +lstToday[i].STATE_ID+')"> Xem</a>';
					_noti += '</div>';
				}
				

			}
		} else {
			_noti += '<div class="item">';
			_noti += '<span>Không có thông báo.</span>';
			_noti += '</div>';
		}
		
		_noti += '<div class="item title">Trước đó</div>';
		if (lstPast.length > 0) {
			for (var j =0; j < lstPast.length; j++) {
				_noti += '<div class="item">';
				
				if (lstPast[j].MSG_STATUS == '1') {
					_noti += '<span class="dot"></span>';
				} else {
					_noti += '<span class="dot bg-none"></span>';
				}

				//format thông báo nhắc việc
				if (lstPast[j].ACTION == '50' || lstPast[j].ACTION == '51') {
					_noti += 'Báo cáo ';
					_noti += '<span class="underline"> '+ FormUtil.escape(lstPast[j].OBJ_NAME) +'</span>';
					_noti += ' kỳ dữ liệu ' + lstPast[j].TIME_NAME;
					_noti += ' được ';
					_noti += '<span class="underline">'+ lstPast[j].ORG_NAME +'</span>';
					_noti += ' yêu cầu thực hiện báo cáo sắp hết hạn ';
					_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead('+ lstPast[j].MSG_ID +', ' +lstPast[j].ACTION +', ' +lstPast[j].OBJ_TYPE + ', ' + lstPast[j].USERGROUP_ROLE+', ' +lstPast[j].OBJ_ID +', ' +lstPast[j].INPUT_GRANT_ID+', ' +lstPast[j].STATE_ID+')"> Xem</a>';
					_noti += '</div>';
				}
				else {
					_noti += 'Báo cáo ';
					_noti += '<span class="underline"> '+ FormUtil.escape(lstPast[j].OBJ_NAME) +'</span>';
					_noti += ' '+ lstPast[j].ACTION_NAME;
					_noti += ' bởi <span class="underline">'+ lstPast[j].ORG_NAME +'</span>';
					_noti += ' vào lúc '+ lstPast[j].SND_HOUR + ' ngày '+ lstPast[j].SND_DT + '. ';
					_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead('+ lstPast[j].MSG_ID +', ' +lstPast[j].ACTION +', ' +lstPast[j].OBJ_TYPE +', ' +lstPast[j].USERGROUP_ROLE+', ' +lstPast[j].OBJ_ID+', ' +lstPast[j].INPUT_GRANT_ID +', ' +lstPast[j].STATE_ID+')"> Xem</a>';
					_noti += '</div>';
				}

			}
		} else {
			_noti += '<div class="item">';
			_noti += '<span>Không có thông báo.</span>';
			_noti += '</div>';
		}
		
		//Set noti list
		$('#' + _opt.notifyBar).html(_noti);
		
	}
	
	
	this.maskAsRead = function (_msg, _state, _type, _role,_obj_id,_id,_sid) {
		
		var _opt = _self._formOpt;
    	var _sql_par = [];
		_sql_par.push(
			{"type":"[I]","value": _msg},
			{"type":"[I]","value": _msg},
			{"type":"[I]","value": user_id},
			{"type":"[I]","value": tenant_id}
			);
		var ret2 = jsonrpc.AjaxJson.executeSQL(_opt.sqlReadNotify,_sql_par);
		if(parseInt(ret2,0) > 0){
			notify.loadNotify();
		}
		
		var _target = mapState[_state];
		if (!_target) {
			alertify.error("Không xác định được trang hành động!");
			return;
		}
		
		if (_state == 1 || _state == 6 || _state == 7 || _state == 8 || _state == 11 || _state == 12 || _state == 50) {
			_target +=_type;
		}
		
		if (_state == 6 && _role == 2) {
			_target = "olap/FNC010&mode=apr"; //Duyệt yêu cầu đính chính
		}
		if(parseInt(_sid)==3 || parseInt(_sid)==4){
			_target +="&sid="+_sid+"&oid="+_obj_id+"&iid="+_id;
		}
		if (_msg != '-1') {
			window.location.href = ctx+'/main/manager.jsp?func=page/' + _target;
		}
	}
	
	this.convertListMsgToString = function (lst) {
		var str = ',';
		for (var i=0; i<lst.length; i++) {
			str += lst[i].MSG_ID;
			str += ',';
		}
		return str;
	}
	
	this.delSingleNotify = function (_msg) {
		
    	DlgUtil.showConfirm("Bạn có muốn xóa thông báo này ?", function (flag) {
            if (flag) {
            	_self.delNotify(',' + _msg + ',');
            }
        });
	}
	
	this.delNotify = function (_msg) {
		var _opt = _self._formOpt;
    	var _sql_par = [];
		_sql_par.push(
			{"type":"[I]","value": user_id},
			{"type":"[I]","value": tenant_id},
			{"type":"[S]","value": _msg}
			);
		
		var ret2 = jsonrpc.AjaxJson.executeSQL(_opt.sqlDelNotifyF,_sql_par);
		if(parseInt(ret2,0) > 0){
			alertify.success("Xóa thành công!");
            loadGrid();
            notify.loadNotify();
		}
		else {
			alertify.error("Không thành công!");
		}
	}
	
	this.readNotify = function (_msg) {
		var _opt = _self._formOpt;
    	var _sql_par = [];
		_sql_par.push(
			{"type":"[I]","value": user_id},
			{"type":"[I]","value": tenant_id},
			{"type":"[S]","value": _msg}
			);
		
		var ret2 = jsonrpc.AjaxJson.executeSQL(_opt.sqlReadLstNotify,_sql_par);
		if(parseInt(ret2,0) > 0){
            loadGrid();
            notify.loadNotify();
		}
		else {
			alertify.error("Không thành công!");
		}
	}
}