
import { useDispatch, useSelector } from 'react-redux';
import React from "react";
import { addReadarrCategory } from "../../../store/actions/ReadarrClientActions"
import ReadarrCategory from "./ReadarrCategory";

// reactstrap components
import {
  FormGroup
} from "reactstrap";


function ReadarrCategoryList(props) {

  const reduxState = useSelector((state) => {
    return {
      categories: state.books.readarr.categories,
      profiles: state.books.readarr.profiles,
      paths: state.books.readarr.paths,
      metadataProfiles: state.books.readarr.metadataProfiles
    }
  });
  const dispatch = useDispatch();


  const createReadarrCategory = () => {
    let newId = Math.floor((Math.random() * 900) + 1);

    while (reduxState.categories.map(x => x.id).includes(newId)) {
      newId = Math.floor((Math.random() * 900) + 1);
    }

    let newCategory = {
      id: newId,
      name: "new-category",
      profileId: reduxState.profiles.length > 0 ? reduxState.profiles[0].id : -1,
      metadataProfileId: reduxState.metadataProfiles.length > 0 ? reduxState.metadataProfiles[0].id : -1,
      rootFolder: reduxState.paths.length > 0 ? reduxState.paths[0].path : "",
      tags: [],
      wasCreated: true
    };

    dispatch(addReadarrCategory(newCategory));
  }


  return (
    <>
      <hr className="my-4" />
      <h6 className="heading-small text-muted">
        Readarr Category Settings
      </h6>
      <div class="table-responsive mt-4 overflow-visible">
        <div>
          <table class="table align-items-center">
            <thead class="thead-dark">
              <tr>
                <th scope="col" class="sort" data-sort="name">Category</th>
                <th scope="col" class="text-right">Actions</th>
              </tr>
            </thead>
            <tbody class="list">
              {reduxState.categories.map((category, key) => {
                return (
                  <React.Fragment key={category.id}>
                    <ReadarrCategory key={category.id} isSubmitted={props.isSubmitted} isSaving={props.isSaving} canConnect={props.canConnect} apiVersion={props.apiVersion} category={{ ...category }} />
                  </React.Fragment>)
              })}
              <tr>
                <td className="text-right" colSpan="2">
                  <FormGroup className="form-group text-right mt-2">
                    <button onClick={createReadarrCategory} className="btn btn-icon btn-3 btn-success" type="button">
                      <span className="btn-inner--icon"><i className="fas fa-plus"></i></span>
                      <span className="btn-inner--text">Add new category</span>
                    </button>
                  </FormGroup>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
      <hr className="my-4" />
    </>
  );
}

export default ReadarrCategoryList;
