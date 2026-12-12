/*
 * Chức năng: QUẢN LÝ THÔNG BÁO GỌI	 MONGO SERVICE
 * Phiên bản: 1.0
 * Ngày tạo: 10/12/2022		Người tạo: Nguyễn Trọng Hiếu
 */

function Notify() {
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
		initCboFilter();
	}

	function initCboFilter() {
		var _opt = _self._formOpt;
		$.ajax({
			url: '/ioc/Notification/getFilterNotification',
			async: false,
			success: function (res) {
				if(res.err_code == 0) {
					var _dataUser = res['data']['sndUsers'];
					var _dataOrg = res['data']['sndOrgs'];
					ComboUtil.setComboData(_opt._cboUser, {value: '-1', text: 'Chọn người gửi'}, 'userName', 'userId', _dataUser);
					ComboUtil.setComboData(_opt._cboOrg, {value: '-1', text: 'Chọn đơn vị gửi'}, 'orgName', 'orgId', _dataOrg);
					loadGrid();
				}
				else {
					console.log(res);
				}
			},
			error: function (err) {
				console.log(err);
			}
		});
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

		var endPoint;
		switch ($("input:radio[name=READ_TYPE]:checked").val()) {
			case "1":
				endPoint = "/getUnReadNotification";
				break;
			case "2":
				endPoint = "/getReadNotification";
				break;
			case "0":
				endPoint = "/getAllNotification";
				break;
		}
		$('#tableNotify').bootstrapTable('destroy').bootstrapTable({
			escape:false,
			sidePagination: 'server',
			url: ctx+'/Notification'+endPoint+'?sndOrg='+$('#'+_opt._cboOrg).val()+'&sndUser='+$('#'+_opt._cboUser).val()
				+'&inputFr='+$('#txtINPUT_FR').val()+'&inputTo='+$('#txtINPUT_TO').val(),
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
			pageSize: 10,
			pageList: [10, 50, 100],
			pagination: true,
			queryParams: function(p) {
				return {
					page: Math.floor(p.offset / p.limit) + 1,
					size: p.limit,
				}
			},
			responseHandler: function(res) {
				return {
					data: res['data']['content'],
					total_size: res['data']['totalElements']
				}
			},
			dataField: 'data',
			totalField: 'total_size',
		});
		$(".do-nicescroll").getNiceScroll().resize();

		$('#btnRead').on("click", function(e) {
			let selectedRow =$('#tableNotify').bootstrapTable('getSelections');
			if (selectedRow.length == 0) {
				alertify.error("Chưa có thông nào được chọn!");
				return;
			}

			var msgSelected = selectedRow.map(e => e.dtlId).join(',');
			$.ajax({
				url: '/ioc/Notification/markAsReadMultipleNotification?dtlIds='+msgSelected,
				async: false,
				success: function (res) {
					if(res.err_code == 0) {
						doLoadNotify();
						loadGrid();
					}
					else {
						alertify.error(res.err_msg);
					}
				},
				error: function (err) {
					console.log(err);
					alertify.error('Thực hiện thất bại');
				}
			});

		});

		$('#btnDel').on("click", function(e) {
			let selectedRow =$('#tableNotify').bootstrapTable('getSelections');
			if (selectedRow.length == 0) {
				alertify.error("Chưa có thông nào được chọn!");
				return;
			}

			var msgSelected = selectedRow.map(e => e.dtlId).join(',');
			$.ajax({
				url: '/ioc/Notification/deleteMultipleNotification?dtlIds='+msgSelected,
				async: false,
				success: function (res) {
					if(res.err_code == 0) {
						doLoadNotify();
						loadGrid();
					}
					else {
						alertify.error(res.err_msg);
					}
				},
				error: function (err) {
					console.log(err);
					alertify.error('Thực hiện thất bại');
				}
			});
		});
	}

	this.formatterMsg = function (value, row, index) {
		var _noti = '';
		if (row.msgStatus == '1') {
			_noti += '<div class="bold">';
			_noti += '<span class="dot"></span>';
		} else {
			_noti += '<div>';
			_noti += '<span class="dot bg-none"></span>';
		}
		_noti += ' '+ row.notification.actionName;
		_noti += '<a href="#" class="link underline" onclick="notify.maskAsRead(' +row.notification.msgId +', ' +row.notification.action +', ' +row.notification.objType +', ' +row.notification.userGroupRole +')"> Xem</a>';
		_noti += '</div>';
		return [
			_noti,
		].join('');
	};

	this.formatterAction = function (value, row, index) {
		return `<a href="#" class="link" onclick="adm023.delSingleNotify('${row.dtlId}')"><span class="fa fa-trash"></span></a>`;
	};

	function doLoadNotify() {
		//init msg for user
		$.ajax({
			url: '/ioc/Notification/initNotification',
			async: true,
			success: function (res) {
				if(res.err_code === 0) {
					renderNotification(res.data);
				}
				else
					console.log('--init notify error:' + res.err_msg);
			},
			error: function (err) {
				console.log('--init notify error:', err);
			}
		});
	}

	function renderNotification(data) {
		var _opt = _self._formOpt;
// 		//Set noti number
		$('#' + _opt.notifyNumber).html(data.unReadMessage);
		if (data.unReadMessage > 0) {
			$('#' + _opt.notifyNumber).show();
		} else {
			$('#' + _opt.notifyNumber).hide();
		}

		var _noti = '';
		_noti += '<div class="item title" id="spnNotifyToday">Hôm nay</div>';
		if (data.lstMessageToday && data.lstMessageToday.length > 0) {
			for (var i =0; i < data.lstMessageToday.length; i++) {
				_noti += '<div class="item">';

				if (data.lstMessageToday[i].msgStatus == '1') {
					_noti += '<span class="dot" style="cursor: pointer" title="Đánh dấu là đã xem" onclick="notify.markAsRead('+ data.lstMessageToday[i].notification.msgId +', ' +data.lstMessageToday[i].notification.action +', ' + data.lstMessageToday[i].notification.objType + ', ' + data.lstMessageToday[i].notification.userGroupRole +')"></span>';
				} else {
					_noti += '<span class="dot bg-none"></span>';
				}

				_noti += data.lstMessageToday[i].notification.actionName;
				_noti += '<a href="#" style="cursor: pointer" class="link underline" onclick="notify.maskAsRead('+ data.lstMessageToday[i].notification.msgId +', ' +data.lstMessageToday[i].notification.action +', ' + data.lstMessageToday[i].notification.objType + ', ' + data.lstMessageToday[i].notification.userGroupRole +')"> Xem</a>';
				_noti += '</div>';
			}
		} else {
			_noti += '<div class="item">';
			_noti += '<span>Không có thông báo.</span>';
			_noti += '</div>';
		}

		_noti += '<div class="item title" id="spnNotifyBefore">Trước đó</div>';
		if (data.lstMessagePrev && data.lstMessagePrev.length > 0) {
			for (var j =0; j < data.lstMessagePrev.length; j++) {
				_noti += '<div class="item">';

				if (data.lstMessagePrev[j].msgStatus == '1') {
					_noti += '<span class="dot" style="cursor: pointer" title="Đánh dấu là đã xem" onclick="notify.markAsRead('+ data.lstMessagePrev[j].notification.msgId +', ' +data.lstMessagePrev[j].notification.action +', ' + data.lstMessagePrev[j].notification.objType + ', ' + data.lstMessagePrev[j].notification.userGroupRole +')"></span>';
				} else {
					_noti += '<span class="dot bg-none"></span>';
				}
				_noti += ' '+ data.lstMessagePrev[j].notification.actionName;
				_noti += '<a href="#" style="cursor: pointer" class="link underline" onclick="notify.maskAsRead('+ data.lstMessagePrev[j].notification.msgId +', ' +data.lstMessagePrev[j].notification.action +', ' +data.lstMessagePrev[j].notification.objType +', ' +data.lstMessagePrev[j].notification.userGroupRole +')"> Xem</a>';
				_noti += '</div>';
			}
		} else {
			_noti += '<div class="item">';
			_noti += '<span>Không có thông báo.</span>';
			_noti += '</div>';
		}

		//Set noti list
		$('#' + _opt.notifyBar).html(_noti);
	}

	this.markAsRead = function (_msg, _state, _type, _role) {
		$.ajax({
			url: "/ioc/Notification/markAsReadNotification?msgId="+_msg,
			method: "GET",
			async: false,
			success: function (res) {
				if(res.err_code == 0) {
					loadGrid();
					notify.loadNotify();
				}
				else {
					alertify.error(res.err_msg);
				}
			},
			error: function (err) {
				console.log('err mark msg:',err);
				alertify.error('Đánh dấu thất bại');
			}
		});
	};

	this.maskAsRead = function (_msg, _state, _type, _role) {
		$.ajax({
			url: "/ioc/Notification/markAsReadNotification?msgId="+_msg,
			method: "GET",
			async: false,
			success: function (res) {
				if(res.err_code == 0) {
					if(window.location.href.indexOf("/admin/ADM023") >= 0) {
						loadGrid();
					}
					notify.loadNotify();
				}
				else {
					alertify.error(res.err_msg);
				}
			},
			error: function (err) {
				console.log('err mark msg:',err);
				alertify.error('Đánh dấu thất bại');
			}
		});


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

		if (_msg != '-1') {
			if(['1','6','7','8','11','12'].includes(_state + "") && _type == 6) {
				_target = 'olap/FNC090';
			}
			window.open(ctx+'/main/manager.jsp?func=page/' + _target, '_blank');

		}
	}

	this.delSingleNotify = function (dtlId) {
		DlgUtil.showConfirm("Bạn có muốn xóa thông báo này ?", function (flag) {
			if (flag) {
				_self.delNotify(dtlId);
			}
		});
	}

	this.delNotify = function (dtlId) {
		$.ajax({
			url: "/ioc/Notification/deleteNotification?dtlId="+dtlId,
			method: "GET",
			async: false,
			success: function (res) {
				if(res.err_code == 0) {
					doLoadNotify();
					loadGrid();
				}
				else {
					alertify.error(res.err_msg);
				}
			},
			error: function (err) {
				console.log('err delete msg:',err);
				alertify.error('Xoá thất bại');
			}
		});
	}

}