/* Vietnamese translation for the jQuery Timepicker Addon */
/* Written by Nguyen Dinh Trung */
(function($) {
	$.timepicker.regional['vi'] = {
		monthNames: ["Tháng 1","Tháng 2","Tháng 3","Tháng 4","Tháng 5","Tháng 6",
			"Tháng 7","Tháng 8","Tháng 9","Tháng 10","Tháng 11","Tháng 12"], // Names of months for drop-down and formatting
		monthNamesShort: ["Th1", "Th2", "Th3", "Th4", "Th5", "Th6", "Th7", "Th8", "Th9", "Th10", "Th11", "Th12"], // For formatting
		dayNames: ["Chủ nhật", "Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5", "Thứ 6", "Thứ 7"], // For formatting
		dayNamesShort: ["CN", "T2", "T3", "T4", "T5", "T6", "T7"], // For formatting
		dayNamesMin: ["CN", "T2", "T3", "T4", "T5", "T6", "T7"], // Column headings for days starting at Sunday
		timeOnlyTitle: 'Chọn giờ',
		timeText: 'Thời gian',
		hourText: 'Giờ',
		minuteText: 'Phút',
		secondText: 'Giây',
		millisecText: 'Mili giây',
		microsecText: 'Micrô giây',
		timezoneText: 'Múi giờ',
		currentText: 'Hiện thời',
		closeText: 'Đóng',
		timeFormat: 'HH:mm',
		timeSuffix: '',
		amNames: ['SA', 'S'],
		pmNames: ['CH', 'C'],
		isRTL: false
	};
	$.timepicker.setDefaults($.timepicker.regional['vi']);
})(jQuery);
