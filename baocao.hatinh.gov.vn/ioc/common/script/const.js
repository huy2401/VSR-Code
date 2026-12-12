var CONST={
	OBJ_STATE:{
		ASSIGN: 1
		,SUBMIT: 2
		,LEADER_APPROVE: 3
		,SENDER_APPROVE: 4
		,REJECT: 5
		,LEADER_UNAPPROVE: 6
		,CORRECTION_REQ: 7
		,SENDER_UNAPPROVE: 8
		,SENDER_REJECT: 9
		,INCOMPLETE: 10
	/*  1	Đã giao
		2	Đã trình lãnh đạo
		3	Đã trình đơn vị giao
		4	Đơn vị giao đã phê duyệt
		5	Yêu cầu nhập lại
		6	Lãnh đạo hủy duyệt để đính chính
		7	Đã gửi yêu cầu đính chính 
		8	Đơn vị giao hủy duyệt để đính chính*/
	}
	,TASK_ID:{
		ASSIGN: 1
		,SUBMIT: 2
		,LEADER_APPROVE: 4
		,SENDER_APPROVE: 8
		,INTERNAL_ASSIGN: 16
	}
	,IND_TYPE_GROUP:{
		NORMAL: 1
		,LABEL: 2
		,SUM: 3
	}
	,ATTR_TYPE:{
		INT: 1
		,DOUBLE: 2
		,STRING: 3
	}
	,IND_TYPE:{
		NORMAL: 1//Chỉ tiêu bình thường
		,NOT_INPUT: 2//Không nhập số liệu
		,SUM: 3//Tổng các chỉ tiêu con
		,AVERAGE: 4//TB cộng các chỉ tiêu con
		,MAX: 5//Lấy max chỉ tiêu con
		,MIN: 6//Lấy min chỉ tiêu con
	},QUES_TYPE:{
		MULTI_CHOICE: 1
		,SINGLE_CHOICE: 2
		,WRITING: 3
		,TEXTAREA: 4
		,TABLE: 5
	}
	,OBJ_STATUS:{
		INACTIVE:1
		,ACTIVE:2
	},FORMULA_TYPE:{
		NORMAL: 1
		,WORD: 2		
	},OBJ_TYPE:{
		NORMAL: 1
		,WORD: 2	
		,LIST:3
		,EFORM:4
	}
	,ATTR_CATEGORY:{
		GROUP: 1
		,LIST: 2
	}
	,OBJ_STATUS_HVTC: {
		EXPORTED: 5
	}
}