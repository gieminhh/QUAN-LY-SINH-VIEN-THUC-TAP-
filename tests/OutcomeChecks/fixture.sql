-- For an empty local *_test schema after the demo dump and migrations 001–007.
INSERT INTO AspNetUsers(Id,UserName,NormalizedUserName,FullName,Email,NormalizedEmail,CreatedAt) VALUES
('e2e-admin','demo_prj36_admin','DEMO_PRJ36_ADMIN','Demo admin','admin@example.test','ADMIN@EXAMPLE.TEST',UTC_TIMESTAMP()),
('e2e-sv','demo_prj36_sv','DEMO_PRJ36_SV','Demo sv','sv@example.test','SV@EXAMPLE.TEST',UTC_TIMESTAMP()),
('e2e-gv','demo_prj36_gv','DEMO_PRJ36_GV','Demo gv','gv@example.test','GV@EXAMPLE.TEST',UTC_TIMESTAMP()),
('e2e-dn','demo_prj36_dn','DEMO_PRJ36_DN','Demo dn','dn@example.test','DN@EXAMPLE.TEST',UTC_TIMESTAMP()),
('e2e-hquang123','hquang123','HQUANG123','Demo hquang123','hquang123@example.test','HQUANG123@EXAMPLE.TEST',UTC_TIMESTAMP());
INSERT INTO AspNetUserRoles(UserId,RoleId) VALUES ('e2e-admin','role_admin'),('e2e-sv','role_student'),('e2e-gv','role_lecturer'),('e2e-dn','role_company'),('e2e-hquang123','role_student');
INSERT INTO campaigns(id,code,name,term_id,major_id,kind,training_system,start_date,end_date,status,created_by_user_id) VALUES
(3,'DEMO-DA','Đồ án mẫu',3,1,'PROJECT','CHINH_QUY','2026-01-01','2028-12-31','OPEN','e2e-admin'),
(5,'DEMO-TT','Thực tập mẫu',3,1,'INTERNSHIP','CHINH_QUY','2026-01-01','2028-12-31','OPEN','e2e-admin');
INSERT INTO campaign_windows(CampaignId,Stage,OpensAt,ClosesAt)
 SELECT c.id,s.stage,'2026-01-01','2028-12-31' FROM campaigns c CROSS JOIN
 (SELECT 'SUBMISSION' AS stage UNION SELECT 'ASSESSMENT' UNION SELECT 'MATCHING') s WHERE c.id IN(3,5);
INSERT INTO campaign_eligibility_policies(CampaignId) VALUES(3),(5);
INSERT INTO student_profiles(id,user_id,student_code,major_id) VALUES (3,'e2e-sv','SV_DEMO_PRJ36',1);
INSERT INTO lecturer_profiles(id,user_id,lecturer_code,faculty_id) VALUES (4,'e2e-gv','GV_DEMO_PRJ36',1);
INSERT INTO companies(Id,OwnerUserId,MajorId,Name,RegistrationCode,Email,ContactName,Address,Status) VALUES
(1,'e2e-dn',1,'Doanh nghiệp mẫu','DEMO1','demo@example.test','Mentor','Vinh','APPROVED');
INSERT INTO company_mentors(Id,CompanyId,UserId,Name) VALUES(1,1,'e2e-dn','Mentor');
INSERT INTO student_assignments(Id,CampaignId,StudentProfileId,LecturerProfileId,CompanyMentorId,AssignedBy,AssignedAt)
 VALUES (1,3,3,4,NULL,'e2e-admin',UTC_TIMESTAMP()),(3,5,3,4,1,'e2e-admin',UTC_TIMESTAMP());
INSERT INTO work_milestones(id,assignment_id,title,starts_on,due_on,created_by_user_id) VALUES(10,3,'Giai đoạn một','2026-11-01','2026-11-30','e2e-gv');
INSERT IGNORE INTO AspNetUsers(Id,UserName,NormalizedUserName,FullName,CreatedAt) VALUES
('fixture-g1','examiner1','EXAMINER1','GV 1',UTC_TIMESTAMP()),('fixture-g2','examiner2','EXAMINER2','GV 2',UTC_TIMESTAMP()),
('fixture-s1','pupil1','PUPIL1','SV 1',UTC_TIMESTAMP()),('fixture-s2','pupil2','PUPIL2','SV 2',UTC_TIMESTAMP());
INSERT IGNORE INTO AspNetUserRoles(UserId,RoleId) VALUES ('fixture-g1','role_lecturer'),('fixture-g2','role_lecturer'),('fixture-s1','role_student'),('fixture-s2','role_student');
INSERT IGNORE INTO lecturer_profiles(id,user_id,lecturer_code,faculty_id) VALUES (601,'fixture-g1','GV601',1),(602,'fixture-g2','GV602',1);
INSERT IGNORE INTO student_profiles(id,user_id,student_code,major_id) VALUES (701,'fixture-s1','SV701',1),(702,'fixture-s2','SV702',1);
INSERT IGNORE INTO lecturer_campaign_quotas(lecturer_profile_id,campaign_id,max_students) VALUES (601,3,1),(602,3,1);
INSERT IGNORE INTO prj_gitlink(UserId,GithubId,Login) SELECT Id,123456,'fixture' FROM AspNetUsers WHERE UserName='demo_prj36_sv';
INSERT IGNORE INTO AspNetUsers(Id,UserName,NormalizedUserName,FullName,CreatedAt) VALUES ('fixture-g3','examiner3','EXAMINER3','GV 3',UTC_TIMESTAMP());
INSERT IGNORE INTO AspNetUserRoles(UserId,RoleId) VALUES ('fixture-g3','role_lecturer');
INSERT IGNORE INTO lecturer_profiles(id,user_id,lecturer_code,faculty_id) VALUES (603,'fixture-g3','GV603',1);

INSERT INTO campaigns(id,code,name,term_id,major_id,kind,training_system,start_date,end_date,status,created_by_user_id) VALUES (8,'MOVE','Thử chuyển đơn vị',3,1,'INTERNSHIP','CHINH_QUY','2026-01-01','2028-12-31','OPEN','e2e-admin');
INSERT INTO companies(Id,OwnerUserId,MajorId,Name,RegistrationCode,Email,ContactName,Address,Status) VALUES (2,'e2e-dn',1,'Đơn vị khác','DEMO2','office@example.test','Mentor','Vinh','APPROVED');
INSERT INTO company_mentors(Id,CompanyId,UserId,Name) VALUES(2,2,'e2e-dn','Mentor B');
INSERT INTO student_assignments(Id,CampaignId,StudentProfileId,LecturerProfileId,CompanyMentorId,AssignedBy,AssignedAt) VALUES (803,8,3,4,1,'e2e-admin',UTC_TIMESTAMP());

UPDATE AspNetUsers SET EmailConfirmed=1 WHERE Id LIKE 'e2e-%';
INSERT INTO work_tasks(assignment_id,title,due_at,created_by_user_id) VALUES (1,'Nộp minh chứng',UTC_TIMESTAMP()+INTERVAL 25 HOUR,'e2e-gv');
