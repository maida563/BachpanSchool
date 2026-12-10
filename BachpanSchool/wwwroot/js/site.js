// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

function initClassSectionCascade(getSectionsUrl, initialSelectedSectionId) {
    var $classDropdown = $("#classDropdown");
    var $sectionDropdown = $("#sectionDropdown");
    var $sectionDiv = $("#sectionDiv");
    var $requiredBadge = $("#sectionRequiredBadge");
    var enforceRequired = $requiredBadge.length > 0;

    if (!$classDropdown.length || !$sectionDropdown.length) {
        return;
    }

    function setSectionRequired(isRequired) {
        if (!enforceRequired) {
            return;
        }
        $sectionDropdown.prop("required", isRequired);
        $requiredBadge.toggle(isRequired);
    }

    function loadSections(classId, selectedSectionId) {
        $sectionDropdown.empty();
        $sectionDiv.hide();
        setSectionRequired(false);

        if (!classId) {
            return;
        }

        $.getJSON(getSectionsUrl, { classId: classId }, function (data) {
            if (data && data.length > 0) {
                $sectionDropdown.append($("<option>", {
                    value: "",
                    text: "-- Select Section --"
                }));

                $.each(data, function (i, section) {
                    $sectionDropdown.append($("<option>", {
                        value: section.sectionId,
                        text: section.sectionName
                    }));
                });

                if (selectedSectionId) {
                    $sectionDropdown.val(String(selectedSectionId));
                }

                setSectionRequired(true);
                $sectionDiv.show();
            }
        });
    }

    $classDropdown.on("change", function () {
        loadSections($(this).val(), "");
    });

    var currentClassId = $classDropdown.val();
    if (currentClassId) {
        if ($sectionDropdown.find("option").length > 1) {
            if (initialSelectedSectionId) {
                $sectionDropdown.val(String(initialSelectedSectionId));
            }
            setSectionRequired(true);
            $sectionDiv.show();
        } else {
            loadSections(currentClassId, initialSelectedSectionId);
        }
    }
}

function initFeeStructureAutofill(getFeeStructureUrl, loadOnInit) {
    var $yearDropdown = $("#academicYearDropdown");
    var $classDropdown = $("#classDropdown");
    var $monthlyInput = $("#feeStructure_MonthlyFee");
    var $annualInput = $("#feeStructure_AnnualFund");
    var $hint = $("#feeStructureHint");
    var $reloadBtn = $("#reloadDefaultFeeBtn");

    if (!$yearDropdown.length || !$classDropdown.length || !$monthlyInput.length || !$annualInput.length) {
        return;
    }

    function fetchAndPopulateFee() {
        var yearId = $yearDropdown.val();
        var classId = $classDropdown.val();

        if (!yearId || !classId) {
            if ($hint.length) {
                $hint.removeClass("alert-success alert-warning").addClass("alert-info")
                    .text("Select both Academic Year and Class to pre-populate the default Fee Structure.");
            }
            return;
        }

        $.getJSON(getFeeStructureUrl, { academicYearId: yearId, classId: classId })
            .done(function (res) {
                if (res && res.found) {
                    $monthlyInput.val(Number(res.monthlyFee).toFixed(2));
                    $annualInput.val(Number(res.annualFund).toFixed(2));
                    if ($hint.length) {
                        $hint.removeClass("alert-info alert-warning").addClass("alert-success")
                            .text("Default Fee Structure loaded for " + res.className + " (" + res.yearName + "): Monthly " + Number(res.monthlyFee).toFixed(2) + ", Annual " + Number(res.annualFund).toFixed(2) + ".");
                    }
                } else {
                    $monthlyInput.val("0.00");
                    $annualInput.val("0.00");
                    if ($hint.length) {
                        $hint.removeClass("alert-info alert-success").addClass("alert-warning")
                            .text("No default Fee Structure is defined yet for this Class & Academic Year. Enter amounts below or define them in Fee Structures.");
                    }
                }
            });
    }

    $yearDropdown.on("change", fetchAndPopulateFee);
    $classDropdown.on("change", fetchAndPopulateFee);

    if ($reloadBtn.length) {
        $reloadBtn.on("click", fetchAndPopulateFee);
    }

    if (loadOnInit && $yearDropdown.val() && $classDropdown.val()) {
        fetchAndPopulateFee();
    }
}

// ---------------------------------------------------------------------
// Red star on every compulsory field (all modules).
// A field is compulsory when it has the HTML "required" attribute or an
// ASP.NET validation rule "data-val-required" (from [Required] / non-nullable).
// ---------------------------------------------------------------------
(function () {
    function findLabel(field) {
        if (field.id) {
            var byFor = document.querySelector('label[for="' + field.id + '"]');
            if (byFor) return byFor;
        }
        var wrapper = field.closest('.mb-3, .mb-4, .form-group, .form-floating, [class*="col-"], .col');
        return wrapper ? wrapper.querySelector('label') : null;
    }

    function markRequiredFields(root) {
        var fields = (root || document).querySelectorAll('input[required], select[required], textarea[required], input[data-val-required], select[data-val-required], textarea[data-val-required]');
        fields.forEach(function (field) {
            var type = (field.getAttribute('type') || '').toLowerCase();
            if (type === 'hidden' || type === 'checkbox' || type === 'radio' || type === 'submit') return;
            if (field.closest('form') && field.closest('form').getAttribute('method') === 'get') return;   // filter bars
            var label = findLabel(field);
            if (!label || label.dataset.starred) return;
            var text = label.textContent || '';
            if (text.indexOf('*') >= 0 || /optional/i.test(text)) return;
            var star = document.createElement('span');
            star.className = 'required-star';
            star.setAttribute('aria-hidden', 'true');
            star.textContent = '*';
            label.appendChild(star);
            label.dataset.starred = '1';
        });
    }

    window.markRequiredFields = markRequiredFields;
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () { markRequiredFields(); });
    } else {
        markRequiredFields();
    }
})();

// ---------------------------------------------------------------------
// Input helpers: data-format="cnic" inserts the dashes (XXXXX-XXXXXXX-X),
// data-format="phone" keeps digits only (03XXXXXXXXX).
// ---------------------------------------------------------------------
document.addEventListener('input', function (e) {
    var el = e.target;
    if (!el || !el.dataset) return;
    if (el.dataset.format === 'cnic') {
        var d = el.value.replace(/\D/g, '').slice(0, 13);
        var out = d.slice(0, 5);
        if (d.length > 5) out += '-' + d.slice(5, 12);
        if (d.length > 12) out += '-' + d.slice(12, 13);
        el.value = out;
    } else if (el.dataset.format === 'phone') {
        el.value = el.value.replace(/\D/g, '').slice(0, 11);
    }
});

// ---------------------------------------------------------------------
// Input helpers: data-format="cnic" inserts the dashes (XXXXX-XXXXXXX-X),
// data-format="phone" keeps digits only (03XXXXXXXXX).
// ---------------------------------------------------------------------
document.addEventListener('input', function (e) {
    var el = e.target;
    if (!el || !el.dataset) return;
    if (el.dataset.format === 'cnic') {
        var d = el.value.replace(/\D/g, '').slice(0, 13);
        var out = d.slice(0, 5);
        if (d.length > 5) out += '-' + d.slice(5, 12);
        if (d.length > 12) out += '-' + d.slice(12, 13);
        el.value = out;
    } else if (el.dataset.format === 'phone') {
        el.value = el.value.replace(/\D/g, '').slice(0, 11);
    }
});
