;;; nowcast.el --- Local activity for Nowcast -*- lexical-binding:t -*-
(require 'json)
(defvar nowcast--timer nil)
(defun nowcast--sample ()
  (with-current-buffer (window-buffer (selected-window))
    (when buffer-file-name
      (let* ((target (expand-file-name "emacs.json" __NOWCAST_JSON_PATH__))
             (temp (make-temp-file (concat target ".")))
             (nowcast--payload (list (cons 'Title (file-name-nondirectory buffer-file-name)) (cons 'State (symbol-name major-mode)) (cons 'Updated (floor (* 1000 (float-time))))))
             (coding-system-for-write 'utf-8-unix))
        (unwind-protect
            (progn
              (with-temp-file temp
                (insert (json-encode nowcast--payload)))
              (rename-file temp target t))
          (when (file-exists-p temp) (delete-file temp)))))))
(when (timerp nowcast--timer) (cancel-timer nowcast--timer))
(setq nowcast--timer (run-with-timer 0 5 #'nowcast--sample))
