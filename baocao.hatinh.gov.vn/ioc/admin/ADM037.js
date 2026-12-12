function Notification() {
	var _self = this;
	this._formOpt = {
		sqlGetNotification: "ADM037_S01",
		sqlGetConfig: "ADM037_S02"
	};
	var json_data_notification = [];
	this.load = doLoad;

	function doLoad() {
		_initControl();
		_bindEvent();
	}

	function _initControl() {
		var _opt=_self._formOpt;
		var strHtml = '';
		try {
			var sql_par_config=RSUtil.buildParam("",[tenant_id]);
			resultConfig = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetConfig,sql_par_config));
			if(resultConfig[0].CONFIG_40 == 1 || resultConfig[0].CONFIG_40 == "1"){
				var sql_par=RSUtil.buildParam("",[tenant_id, tenant_id, org_id, tenant_id, tenant_id, org_id]);
				json_data_notification = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetNotification,sql_par));
				var jsonObject = new Object();
				$.ajax({
					url: '/ioc/Notification/getNotifyUserChangePass',
					async: false,
					success: function (res) {
						if(res.err_code == 0) {
							if(res.data !=null && res.data !=''){
								jsonObject.CONTENT = res.data.content;
								jsonObject.HEADER = res.data.header;
								jsonObject.NOTIFICATION_ID = res.data.notId;
								jsonObject.FILE_NAME = "";
								json_data_notification.push(jsonObject);
							}
						}
						else {
							console.log(res);
						}
					},
					error: function (err) {
						console.log(err);
					}
				});
				strHtml += '<marquee onmouseover="this.stop();" onmouseout="this.start();">';
				for(var i=0; i< json_data_notification.length; i++){
					var item = json_data_notification[i];
					strHtml += '<a href="#" notification_id="'+ item.NOTIFICATION_ID +'" name="btnShowNotification" style="color:red; text-decoration: none; margin-left: 20px;">• '+ item.HEADER +'</a>';
					file_name = item.FILE_NAME;
					if(file_name != ''){
						let _hostName = window.location.protocol + '//' + window.location.host;
						let path = _hostName + '/ioc/upload/downloadFileFromMinIOPrint/' + file_name;
						strHtml += '<a href="'+ path +'" style="text-decoration: none; margin-left: 5px;">• Tệp đính kèm </a>';
					}
				}

				strHtml += '</marquee>';

				$('#divNotification').html(DOMPurify.sanitize(strHtml));
				$('a[name="btnShowNotification"]').click(function(){
					var id = $(this).attr('notification_id');
					var notificationInfo = jQuery.grep(json_data_notification, function (n, j) {
						return (n.NOTIFICATION_ID == id);
					});
					if(notificationInfo != null && notificationInfo.length > 0){
						$('#divHeaderNotification').html(notificationInfo[0].HEADER);
						$('#divContentNotification').html(notificationInfo[0].CONTENT);
						$("#popupNotification").modal("show");
					}
				});
				if(json_data_notification.length==0){
					$("#divNotTitle").hide();
				}
			}else{
				var sql_par=RSUtil.buildParam("",[tenant_id, tenant_id, org_id, tenant_id, tenant_id, org_id]);
				json_data_notification = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetNotification,sql_par));
				strHtml += '<marquee onmouseover="this.stop();" onmouseout="this.start();">';
				for(var i=0; i< json_data_notification.length; i++){
					var item = json_data_notification[i];
					strHtml += '<a href="#" notification_id="'+ item.NOTIFICATION_ID +'" name="btnShowNotification" style="color:red; text-decoration: none; margin-left: 20px;">• '+ item.HEADER +'</a>';
					file_name = item.FILE_NAME;
					if(file_name != ''){
						let _hostName = window.location.protocol + '//' + window.location.host;
						let path = _hostName + '/ioc/upload/downloadFileFromMinIOPrint/' + file_name;
						strHtml += '<a href="'+ path +'" style="text-decoration: none; margin-left: 5px;">• Tệp đính kèm </a>';
					}
				}

				strHtml += '</marquee>';

				// $('#divNotification').html(strHtml);
				$('#divNotification').html(DOMPurify.sanitize(strHtml));
				$('a[name="btnShowNotification"]').click(function(){
					var id = $(this).attr('notification_id');
					var notificationInfo = jQuery.grep(json_data_notification, function (n, j) {
						return (n.NOTIFICATION_ID == id);
					});
					if(notificationInfo != null && notificationInfo.length > 0){
						$('#divHeaderNotification').html(notificationInfo[0].HEADER);
						$('#divContentNotification').html(notificationInfo[0].CONTENT);
						$("#popupNotification").modal("show");
					}
				});
				if(json_data_notification.length==0){
					$("#divNotTitle").hide();
				}
			}


		}
		catch (e) {
			debugger;
			console.log(e);
		}

	}
	function _bindEvent(){
		$('#btnClosePopupNotification').click(function(){
			$("#popupNotification").modal("hide");
		});
	}
}
