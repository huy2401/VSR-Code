

/* JSONRpcClient constructor */
raiseError=function(e) {
	//alert('raiseError Lỗi '+e);
	throw new Error(e);
}
var ctx='/ioc';
var RSUtil={
		initRest: function (_uuid,_ctx) {
			try {
			    //jsonrpc = new JSONRpcClient("/eStudy/JSON-RPC");
			    //company_id=jsonrpc.RPCCommon.getCompany_id();
			    jsonrpc={};
			    // if(!_uuid) _uuid="thu@nnc";
			    if(!_ctx) _ctx="/ioc";
			    jsonrpc.AjaxJson=new RestService(_uuid,_ctx+"/RestService");
			} 
			catch (e){	
				alert('initRest error '+e.message);
			}
		},
		buildParam:function(_prefix,_val_ar) {
			var _par_ar=[];
			for(var i1=0;i1<_val_ar.length;i1++) {
				_par_ar.push({"name":"["+_prefix+i1+"]","value": _val_ar[i1]});
			}
			return _par_ar;
		},
		
		buildParamEx:function(_prefix,_list,_obj,_type) {
			var _par_ar=[];
			var _val_ar=_list.split(',');
			if(_type) {
				var _type_ar=_type.split(',');
				if(_obj) {
					for(var i1=0;i1<_val_ar.length;i1++) {
						//console.log("type["+_type_ar[i1]+"]="+_obj[_val_ar[i1]])
						var _tmp=_obj[_val_ar[i1]];
						if(_type_ar[i1]=="S" && !(_tmp)){
							_tmp="";
						}
						_par_ar.push({"type":"["+_type_ar[i1]+"]","value":_tmp});
					}
				}
			}
			else {
				if(_obj) {
					for(var i1=0;i1<_val_ar.length;i1++) {
						_par_ar.push({"name":"["+_prefix+i1+"]","value": _obj[_val_ar[i1]]});
					}
				}
				else {
					for(var i1=0;i1<_val_ar.length;i1++) {
						_par_ar.push({"name":"["+_prefix+i1+"]","value": _val_ar[i1]});
					}
				}
			}
			return _par_ar;
		},
		setSysParam:function(_par_ar,_param) {
			var v_par=_par_ar;
			if(!v_par) v_par=[];
			for(var i1=0;i1<_param.length;i1++) {
				//console.log('_param['+i1+']='+_param[i1]);
				v_par.push({"name":"[S"+i1+"]","value":_param[i1]});
			}
			return v_par;
		},
		addParam:function addParam(_par_ar,_prefix,_val_ar) {
			if(_par_ar==undefined) _par_ar=[];
			for(var i1=0;i1<_val_ar.length;i1++) {
				_par_ar.push({"name":"["+_prefix+i1+"]","value": _val_ar[i1]});
			}
			return _par_ar;
		},
		parseJson: function (jsonData) {
			var rt;
			try {
				rt=JSON.parse(jsonData);
			}
			catch(e) {
				console.log('parseJson error='+e);
			}
			return rt;
		},
		encode: function(_sql) {
			if(_sql.startsWith("SQL:")) {
				var new_sql=_sql.substring(4);
				var aes=new AesUtil();
				_sql="SQL:"+aes.encrypt(new_sql);
			}
			return _sql;
		}
};

function initRest(_uuid,_ctx) {
	try {
	    //jsonrpc = new JSONRpcClient("/eStudy/JSON-RPC");
	    //company_id=jsonrpc.RPCCommon.getCompany_id();
	    jsonrpc={};
	    // if(!_uuid) _uuid="thu@nnc";
	    if(!_ctx) _ctx="/ioc";
	    jsonrpc.AjaxJson=new RestService(_uuid,_ctx+"/RestService");
	} 
	catch (e){	
		alert('initRest error '+e.message);
	}
}


RestServiceXXX =function(_uuid,_url) {
	// if(_uuid==undefined) _uuid="thu@nnc";
	this.uuid=_uuid;
	var base_url="";
	if(!_url)
		this.serviceURL=base_url+"/ioc/RestService";
	else
		this.serviceURL=base_url+_url;
	console.log("RestService="+this.serviceURL);
};

RestService =function(_uuid,_url) {
	 // if(_uuid==undefined) _uuid="thu@nnc";
	 if(RestInfo) {
		 this.fcode=RestInfo.func_code;
		 this.serviceURL=RestInfo.base_url;
		 this.uuid=RestInfo.uuid;
	 }
	 else {
		 var base_url="";
		 if(!_url)
			 this.serviceURL=base_url+"/ioc/RestService";
		 else
			 this.serviceURL=base_url+_url;
	 }
	 console.log('RestInfo='+JSON.stringify(RestInfo));
	 //console.log("RestService="+this.serviceURL);
};



RestService.prototype.syncCall=function(_jsonData) {
	var _self=this;
	//alert("begin syncCall()=");
	if (!_jsonData.fcode) _jsonData.fcode = this.fcode;
	if (!_jsonData.uuid) _jsonData.uuid = this.uuid;
	var _data=JSON.stringify(_jsonData); 
	console.log('syncCall _data='+_data);
	var rt=$.ajax({
	    url : _self.serviceURL,
	    type: "POST",
	    data : _data,
	    contentType: "text/plain; charset=utf-8",
	    async: false
	}).responseText;
	//alert("syncCall()="+rt);
	//console.log("rt="+rt);
	if(rt != null && rt != 'null'){
		var result = RSUtil.parseJson(rt);
		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
			let _hostName = window.location.protocol + '//' + window.location.host;
			let path = _hostName + '/ioc/page/expired.html';
			if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
				window.location.href = _hostName + '/ioc/page/expired1.html';
			else
				window.location.href = path;
		}
	}		
	return rt;	
	
};
RestService.prototype.asyncCall=function(_jsonData,_cb) {
	//alert("begin syncCall()=");
	var _self=this;
	if (!_jsonData.fcode) _jsonData.fcode = this.fcode;
	if (!_jsonData.uuid) _jsonData.uuid = this.uuid;
	var _data=JSON.stringify(_jsonData); 
	console.log('asyncCall _data='+_data);
	var rt=$.ajax({
	    url :  _self.serviceURL,
	    type: "POST",	    
	    data : _data,
	    contentType: "text/plain; charset=utf-8",
	    success: function(data) {
	    	//called when successful
	    	if(data != null && data != 'null'){
	    		var result = RSUtil.parseJson(data);
	    		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
	    			let _hostName = window.location.protocol + '//' + window.location.host;
	    			let path = _hostName + '/ioc/page/expired.html';
					if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
						window.location.href = _hostName + '/ioc/page/expired1.html';
					else
	    				window.location.href = path;
	    		}
	    	}
	    	_cb(data);
	    },
	});
	//alert("syncCall()="+rt);	
	return rt;
};

RestService.prototype.ajaxExecuteQueryP=function(_strSQL,_par,_pg,_mr) {
	var _self=this;
	_postdata= {
		 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
		 	"uuid":this.uuid,
		 	"fcode":this.fcode,
		 	"params":[RSUtil.encode(_strSQL)],
		 	"options":_par
		 };	
	_postJson={postData:JSON.stringify(_postdata), page:_pg || 1, rows:_mr};
	//var _data=JSON.stringify(_postJson); 
	var rt=$.ajax({
	    url : _self.serviceURL,
	    type: "GET",
	    data : _postJson,//_data,
	    contentType: "text/plain; charset=utf-8",
	    async: false
	}).responseText;
	//{\"total\": "+total+",\"page\": "+p+",\"records\": "+row_cnt+",\"rows\" : "+pageData+" }
	if(rt != null && rt != 'null'){
		var result = RSUtil.parseJson(rt);
		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
			let _hostName = window.location.protocol + '//' + window.location.host;
			let path = _hostName + '/ioc/page/expired.html';
			if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
				window.location.href = _hostName + '/ioc/page/expired1.html';
			else
				window.location.href = path;
		}
	}
	return rt;
}


RestService.prototype.setVariable=function(_var_ar) {
	var _jsonData={
		 	"func":"setVariable",
		 	"params":[],
		 	"options":_var_ar
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};

RestService.prototype.getDefById=function(sqlid,rest_url) {
	var _self=this;
	var _jsonData={
		 	"func":"getDefById",
		 	"fcode":this.fcode,
		 	"params":[sqlid]
		 };
	var _url=rest_url;
	if(!_url) _url=_self.serviceURL;
	var _data=JSON.stringify(_jsonData); 
	//console.log('loadSqlById _url='+_url+" sqlid="+sqlid+" _jsonData="+_jsonData);
	var rt=$.ajax({
	    url : _url,
	    type: "POST",
	    data : _data,
	    contentType: "text/plain; charset=utf-8",
	    async: false
	}).responseText;
	//console.log('loadSqlById='+rt);
	if(rt != null && rt != 'null'){
		var result = RSUtil.parseJson(rt);
		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
			let _hostName = window.location.protocol + '//' + window.location.host;
			let path = _hostName + '/ioc/page/expired.html';
			if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
				window.location.href = _hostName + '/ioc/page/expired1.html';
			else
				window.location.href = path;
		}
	}
	return rt;
};
RestService.prototype.loadSqlById=function(sqlid,rest_url) {
	var _self=this;
	var _jsonData={
			"uuid": this.uuid,
		 	"func":"loadSqlById",
		 	"fcode":this.fcode,
		 	"params":[sqlid]
		 };
	var _url=rest_url;
	if(!_url) _url=_self.serviceURL;
	var _data=JSON.stringify(_jsonData); 
	//console.log('loadSqlById _url='+_url+" sqlid="+sqlid+" _jsonData="+_jsonData);
	var rt=$.ajax({
	    url : _url,
	    type: "POST",
	    data : _data,
	    contentType: "text/plain; charset=utf-8",
	    async: false
	}).responseText;
	//console.log('loadSqlById='+rt);
	if(rt != null && rt != 'null'){
		var result = RSUtil.parseJson(rt);
		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
			let _hostName = window.location.protocol + '//' + window.location.host;
			let path = _hostName + '/ioc/page/expired.html';
			if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
				window.location.href = _hostName + '/ioc/page/expired1.html';
			else
				window.location.href = path;
		}
	}
	return rt;
};
RestService.prototype.uploadMediaBase64=function(base64Data,fileType) {
	//alert("begin syncCall()=");
	//var _param=sp_param;
	//var _jsonStr=JSON.stringify(_objData);
	var _jsonData={
		 	"func":"uploadMediaBase64",
		 	"params":[base64Data,fileType]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
RestService.prototype.deleteMedia=function(_mediaId) {
	//alert("begin syncCall()=");
	//var _param=sp_param;
	//var _jsonStr=JSON.stringify(_objData);
	var _jsonData={
		 	"func":"deleteMedia",
		 	"params":[_mediaId]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
RestService.prototype.getSystemDate=function(_format) {
	//alert("begin syncCall()=");
	//var _param=sp_param;
	//var _jsonStr=JSON.stringify(_objData);
	if(!_format) _format="DD/MM/YYYY HH24:MI:SS";
	var _jsonData={
		 	"func":"getSystemDate",
		 	"params":[_format]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
RestService.prototype.excecuteInsertOrUpdate=function(_mode,_defId,_objData) {
	//alert("begin syncCall()=");
	//var _param=sp_param;
	var _jsonStr=JSON.stringify(_objData);
	var _jsonData={
		 	"func":"excecuteInsertOrUpdate",
		 	"params":[_mode,_defId,_jsonStr]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
RestService.prototype.ajaxCALL_SP_I=function(sp_name,sp_param) {
	//alert("begin syncCall()=");
	
	var _param=sp_param;
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SP_I",
		 	"params":[sp_name,_param]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		var rt_ob=JSON.parse(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		return rt_ob.result;
	}
	
};
RestService.prototype.ajaxCALL_MYSQL_SP_R=function(sp_name,sp_param,sp_type) {
	//alert("begin syncCall()=");
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_MYSQL_SP_R",
		 	"params":[sp_name,sp_param,sp_type]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return RSUtil.parseJson(rt);
	}
	
};

RestService.prototype.ajaxCALL_SQL_SP_R=function(sp_name,sp_param,sp_type) {
	//alert("begin syncCall()=");
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SQL_SP_R",
		 	"params":[sp_name,sp_param,sp_type]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return RSUtil.parseJson(rt);
	}
};
RestService.prototype.ajaxCALL_SP_S=function(sp_name,sp_param) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SP_S",
		 	"params":[sp_name,_param]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		var rt_ob=JSON.parse(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		return rt_ob.result;
	}
};
RestService.prototype.ajaxCALL_SP_C=function(sp_name,sp_param) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SP_C",
		 	"params":[sp_name,_param]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		var rt_ob=JSON.parse(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		return rt_ob.result;
	}
};
RestService.prototype.ajaxCALL_SP_X=function(sp_name,sp_param) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SP_X",
		 	"params":[sp_name,_param]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		console.log('ajaxCALL_SP_X rt='+rt.length);
		return rt;
	}
};
RestService.prototype.ajaxCALL_SP_R=function(sp_name,sp_param,sp_out) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	if(!sp_out) sp_out=[];
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SP_R",
		 	"params":[sp_name,_param,sp_out.length]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		var rt_ob=RSUtil.parseJson(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		for(var i1=0;i1<sp_out.length;i1++) {
			sp_out[i1]=rt_ob.out_var[i1];
		}
		return RSUtil.parseJson(rt_ob.result);
	}
};
RestService.prototype.dbCALL_SP_R=function(db_name,sp_name,sp_param,sp_out) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	if(!sp_out) sp_out=[];
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"dbCALL_SP_R",
		 	"params":[db_name,sp_name,_param,sp_out.length]
		 };
	
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		//console.log(sp_name+'.rt='+rt);
		var rt_ob=RSUtil.parseJson(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		//console.log(sp_name+'.ob_rt.out_var='+ob_rt.out_var.length);
		for(var i1=0;i1<sp_out.length;i1++) {
			sp_out[i1]=rt_ob.out_var[i1];
		}
		
		return RSUtil.parseJson(rt_ob.result);
	}
};
RestService.prototype.ajaxCALL_SP_O=function(sp_name,sp_param,sp_out) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	if(!sp_out) sp_out=[];
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_SP_O",
		 	"params":[sp_name,_param,sp_out.length]
		 };
	
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		//console.log(sp_name+'.rt='+rt);
		var rt_ob=RSUtil.parseJson(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		//console.log(sp_name+'.ob_rt.out_var='+ob_rt.out_var.length);
		for(var i1=0;i1<sp_out.length;i1++) {
			sp_out[i1]=rt_ob.out_var[i1];
		}
		
		return RSUtil.parseJson(rt_ob.result);
	}
};
RestService.prototype.dbCALL_SP_O=function(db_name,sp_name,sp_param,sp_out) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	if(!sp_out) sp_out=[];
	sp_name=RSUtil.encode(sp_name);
	console.log('dbCALL_SP_O.sp_name='+sp_name);
	var _jsonData={
		 	"func":"dbCALL_SP_O",
		 	"params":[db_name,sp_name,_param,sp_out.length]
		 };
	
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		console.log(sp_name+'.rt='+rt);
		var rt_ob=RSUtil.parseJson(rt);
		if(rt_ob.error_code==1) raiseError(rt_ob.error_msg);
		//console.log(sp_name+'.ob_rt.out_var='+ob_rt.out_var.length);
		for(var i1=0;i1<sp_out.length;i1++) {
			sp_out[i1]=rt_ob.out_var[i1];
		}
		
		return RSUtil.parseJson(rt_ob.result);
	}
};
RestService.prototype.ajaxCALL_PLSQL_SP_O=function(sp_name,sp_param) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"ajaxCALL_PLSQL_SP_O",
		 	"params":[sp_name,_param]
		 };
	
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		console.log(sp_name+'.rt='+rt);
		var ob_rt=RSUtil.parseJson(rt);
		//console.log(sp_name+'.ob_rt.out_var='+ob_rt.out_var.length);
		return RSUtil.parseJson(ob_rt.result);
	}
};
RestService.prototype.dbCALL_PLSQL_SP_O=function(db_name,sp_name,sp_param) {
	//alert("begin syncCall()=");
	var _param=sp_param;
	sp_name=RSUtil.encode(sp_name);
	var _jsonData={
		 	"func":"dbCALL_PLSQL_SP_O",
		 	"params":[db_name,sp_name,_param]
		 };
	
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		//console.log(sp_name+'.rt='+rt);
		var ob_rt=RSUtil.parseJson(rt);
		//console.log(sp_name+'.ob_rt.out_var='+ob_rt.out_var.length);
		return RSUtil.parseJson(ob_rt.result);
	}
};

RestService.prototype.ajaxGetComboTag=function(_sql,_disp,_sel) {
	//alert("begin syncCall()=");
	var _jsonData={
		 	"func":"ajaxGetComboTag",
		 	"params":[_sql,_disp,_sel]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.ajaxGetRowsByValue=function(_table,_field,_value) {
	//alert("begin syncCall()=");
	var _jsonData={
		 	"func":"ajaxGetRowsByValue",
		 	"params":[_table,_field,_value]
		 };
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};

RestService.prototype.dbExecuteQuery=function(db_name,sql,sqlpar,parType) {
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteQuery",
		 	"params":[db_name,sql,parType],
		 	"options":arguments[2]
	};
	
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return RSUtil.parseJson(rt);
	}
	
};

RestService.prototype.ajaxExecuteQuery=function(sql,sqlpar,parType) {
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteQuery",
		 	"params":["",sql,parType],
		 	"options":arguments[1]
	};
	
	
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return RSUtil.parseJson(rt);
	}
	
};

RestService.prototype.dbExecuteQueryO=function(db_name,sql,sqlpar,parType) {
	console.log('dbExecuteQueryO sql='+sql);
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteQueryO",
		 	"params":[db_name,sql,parType],
		 	"options":arguments[2]
	};
	//console.log('_jsonData='+JSON.stringify(_jsonData));
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
RestService.prototype.ajaxExecuteQueryO=function(sql,sqlpar,parType) {
	//alert("begin syncCall()=");
	//console.log('ajaxExecuteQueryO sql='+sql);
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteQueryO",
		 	"params":["",sql,parType],
		 	"options":arguments[1]
	};
	//console.log('_jsonData='+JSON.stringify(_jsonData));
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		//alert("xxx")
		var rt=this.syncCall(_jsonData);
		//rt = rt.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/\$/g, '&#36;');//
		return rt;
	}
	
};
RestService.prototype.dbFirstRowO=function(db_name,sql,sqlpar) {
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"getFirstRowO",
		 	"params":[db_name,sql],
		 	"options":arguments[2]
	};
	
	//console.log('_jsonData='+JSON.stringify(_jsonData));
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		console.log('getFirstRowO.rt='+rt);
		return RSUtil.parseJson(rt);
	}
	
};

RestService.prototype.getFirstRowO=function(sql,sqlpar) {
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"getFirstRowO",
		 	"params":["",sql],
		 	"options":arguments[1]
	};
	
	//console.log('_jsonData='+JSON.stringify(_jsonData));
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		console.log('getFirstRowO.rt='+rt);
		return RSUtil.parseJson(rt);
	}
	
};
RestService.prototype.dbOneValue=function(db_name,sql,sqlpar) {
	//alert("begin syncCall()=");
	
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"getOneValue",
		 	"params":[db_name,sql],
		 	"options":arguments[2]
	};
	var rt=this.syncCall(_jsonData);
	return rt;
};

RestService.prototype.getOneValue=function(sql,sqlpar) {
	//alert("begin syncCall()=");
	
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"getOneValue",
		 	"params":["",sql],
		 	"options":arguments[1]
	};
	var rt=this.syncCall(_jsonData);
	return rt;
};
RestService.prototype.dbExecute=function(db_name,sql) {
	//alert("begin syncCall()=");

	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"execute",
		 	"params":[db_name,sql],
		 	"options":arguments[2]
	};
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.executeSQL=function(sql,sql_par) {
	//alert("begin syncCall()=");

	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"executeSQL",
		 	"params":["",sql],
		 	"options":arguments[1]
	};
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.execute=function(sql,sql_par) {
	//alert("begin syncCall()=");

	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"execute",
		 	"params":["",sql],
		 	"options":arguments[1]
	};
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.dbExecuteUpdateEx=function(db_name,sql,sql_par,retField) {
	//alert("begin syncCall()=");
	var _jsonData;
	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func": "ajaxExecuteUpdateEx",
		 	"uuid": this.uuid,
		 	"params": [db_name,sql,retField],
		 	"options": sql_par
	};
	
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.ajaxExecuteUpdateEx=function(sql,sql_par,retField) {
	//alert("begin syncCall()=");
	var _jsonData;
	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteUpdateEx",
		 	"uuid":this.uuid,
		 	"params":["",sql,retField],
		 	"options":sql_par
	};
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};

RestService.prototype.dbExecuteUpdateJ=function(db_name,sql,sql_par) {
	//alert("begin syncCall()=");
	var _jsonData;
	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func": "ajaxExecuteUpdateJ",
		 	"uuid": this.uuid,
		 	"params": [db_name,sql],
		 	"options": sql_par
	};
	
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.ajaxExecuteUpdateJ=function(sql,sql_par) {
	//alert("begin syncCall()=");
	var _jsonData;
	var _jsonData;
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteUpdateJ",
		 	"uuid":this.uuid,
		 	"params":["",sql],
		 	"options":sql_par
	};
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
};
RestService.prototype.dbExecuteQueryJ=function(db_name,sql,sqlpar) {
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteQueryJ",
		 	"params":[db_name,sql],
		 	"options":arguments[2]
	};
	//console.log('_jsonData='+JSON.stringify(_jsonData));
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
RestService.prototype.ajaxExecuteQueryJ=function(sql,sqlpar) {
	//alert("begin syncCall()=");
	var _jsonData;
	//alert('RestService.prototype.execute arguments.length='+arguments.length);
	var arg_len=arguments.length;
	var last_agr=arguments[arguments.length-1];
	if(typeof last_agr == "function") {
		arg_len=arg_len-1;
	}
	sql=RSUtil.encode(sql);
	_jsonData={
		 	"func":"ajaxExecuteQueryJ",
		 	"params":["",sql],
		 	"options":arguments[1]
	};
	//console.log('_jsonData='+JSON.stringify(_jsonData));
	if(typeof last_agr == "function") {
		this.asyncCall(_jsonData,last_agr);
	}
	else {
		var rt=this.syncCall(_jsonData);
		return rt;
	}
	
};
/*
RestService.prototype.doForecast=function(inData,fcSize,fcPar) {
	  var _jsonData={
	       "func":"doForecast",
	       "params":[inData,fcSize,fcPar]
	     };
	  var last_agr=arguments[arguments.length-1];
	  if(typeof last_agr == "function") {
	    this.asyncCall(_jsonData,last_agr);
	  }
	  else {
	    var rt=this.syncCall(_jsonData);
	    return rt;
	  }
	};
*/
	RestService.prototype.doForecast=function(inData,fcSize,fcPar) {
		//alert('xxxxxxx');
		var _jsonData={
			 	"func":"doForecast",
			 	"params":[fcSize,fcPar],
			 	"options":inData
			 };
		var last_agr=arguments[arguments.length-1];
		if(typeof last_agr == "function") {
			this.asyncCall(_jsonData,last_agr);
		}
		else {
			var rt=this.syncCall(_jsonData);
			return rt;
		}
	};

RestService.prototype.loadSqlDashPublicByDashId=function(dashId,rest_url) {
	var _self=this;
	var _domain = window.location.hostname;
	var _jsonData={
		"uuid": this.uuid,
		"func":"loadSqlDashPublicByDashId",
		"fcode":this.fcode,
		"params":[dashId, _domain]
	};
	var _url=rest_url;
	if(!_url) _url=_self.serviceURL;
	var _data=JSON.stringify(_jsonData);
	//console.log('loadSqlById _url='+_url+" sqlid="+sqlid+" _jsonData="+_jsonData);
	var rt=$.ajax({
		url : _url,
		type: "POST",
		data : _data,
		contentType: "text/plain; charset=utf-8",
		async: false
	}).responseText;
	//console.log('loadSqlById='+rt);
	if(rt != null && rt != 'null'){
		var result = RSUtil.parseJson(rt);
		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
			let _hostName = window.location.protocol + '//' + window.location.host;
			let path = _hostName + '/ioc/page/expired.html';
			if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
				window.location.href = _hostName + '/ioc/page/expired1.html';
			else
				window.location.href = path;
		}
	}
	return rt;
};

RestService.prototype.removeSqlDashPublicByDashId=function(dashId,rest_url) {
	var _self=this;
	var _domain = window.location.hostname;
	var _jsonData={
		"uuid": this.uuid,
		"func":"removeSqlDashPublicByDashId",
		"fcode":this.fcode,
		"params":[dashId, _domain]
	};
	var _url=rest_url;
	if(!_url) _url=_self.serviceURL;
	var _data=JSON.stringify(_jsonData);
	//console.log('loadSqlById _url='+_url+" sqlid="+sqlid+" _jsonData="+_jsonData);
	var rt=$.ajax({
		url : _url,
		type: "POST",
		data : _data,
		contentType: "text/plain; charset=utf-8",
		async: false
	}).responseText;
	//console.log('loadSqlById='+rt);
	if(rt != null && rt != 'null'){
		var result = RSUtil.parseJson(rt);
		if(result != null && result != undefined && result.error_code != undefined && result.error_code == 2){
			let _hostName = window.location.protocol + '//' + window.location.host;
			let path = _hostName + '/ioc/page/expired.html';
			if(_hostName.indexOf("baocao.mt.gov.vn")>-1)
				window.location.href = _hostName + '/ioc/page/expired1.html';
			else
				window.location.href = path;
		}
	}
	return rt;
};